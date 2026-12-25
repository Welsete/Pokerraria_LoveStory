using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Battling;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Effects;

namespace Pokerraria.Content.Effects;

/// <summary>
///     A world that never stands still: leaves and petals on the wind, gusts that curl, fireflies, light on the water,
///     embers and eyes that open in the dark. This part is what's in the air around the player; what crosses the sky is
///     in <c>LivingWorldSky.cs</c> and what the Pokémon and the player leave behind in <c>LivingWorldCompany.cs</c>.
///     Only on the local player's screen, and only to look at: nothing here can be caught or hurt.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed partial class LivingWorld : ModSystem
{
    private sealed class Gust
    {
        public Vector2 From;
        public float Head;
        public int Way, Seed;
        public Color Color;
    }

    private sealed class Pair
    {
        public Vector2 At;
        public float Age, Length;
        public Color Color;
        public int Seed;
    }

    private static readonly Motes Air = new(300);
    private static readonly List<Gust> Gusts = [];
    private static readonly List<Pair> Eyes = [];

    // How much goes on: all of it, less than half, or nothing
    private static float Amount => ClientConfig.Instance.LivingWorld switch { LivingWorldAmount.Off => 0f, LivingWorldAmount.Light => 0.45f, _ => 1f };

    public override void Load()
    {
        SkyManager.Instance[SkyKey] = new Far();
        On_Main.DrawDust += DrawAir;
    }

    public override void Unload()
    {
        Clear();
        if (SkyManager.Instance[SkyKey] is not { } sky)
            return;
        SkyManager.Instance._activeSkies.Remove(sky);
        SkyManager.Instance._effects.Remove(SkyKey);
    }

    public override void ClearWorld() => Clear();

    public override void OnWorldUnload() => Clear();

    private static void Clear()
    {
        Air.Clear();
        Gusts.Clear();
        Eyes.Clear();
        Swimmers.Clear();
        ClearSky();
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || Main.LocalPlayer is not { active: true } player)
            return;
        var amount = Amount;
        if (amount <= 0f)
        {
            Clear();
            return;
        }

        var battle = BattleClient.LocalBattleOngoing;
        var outside = player.Center.Y / 16f < Main.worldSurface && !player.ZoneSkyHeight;
        // A battle has lights enough of its own
        Breathe(player, outside, battle ? amount * 0.4f : amount);
        if (!battle)
        {
            Steps(player);
            BreathOfPokemon(amount);
            UpdateGusts(player, outside, amount);
            UpdateEyes(player, outside, amount);
        }

        UpdateSwimmers(player, amount);
        Air.Update(outside ? Main.windSpeedCurrent * 1.1f : 0f);
        Air.Settle((look, at) => Solid(at) || (look is not (Look.Bubble or Look.Star or Look.Drop) && Wet(at)));
        UpdateSky(player, outside && !battle);
    }

    // The part of the world on the screen
    private static Rectangle View
    {
        get
        {
            var size = new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom;
            var corner = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) / 2f - size / 2f;
            return new Rectangle((int)corner.X, (int)corner.Y, (int)size.X, (int)size.Y);
        }
    }

    private static bool Solid(Vector2 at)
    {
        int x = (int)(at.X / 16f), y = (int)(at.Y / 16f);
        return !WorldGen.InWorld(x, y, 2) || (Main.tile[x, y] is { HasUnactuatedTile: true } tile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]);
    }

    private static bool Wet(Vector2 at) => WorldGen.InWorld((int)(at.X / 16f), (int)(at.Y / 16f), 2) && Main.tile[(int)(at.X / 16f), (int)(at.Y / 16f)].LiquidAmount > 100;

    // In the open: nothing solid there, no water and, outside, no wall behind it
    private static bool Open(Vector2 at, bool outside)
        => !Solid(at) && !Wet(at) && (!outside || Main.tile[(int)(at.X / 16f), (int)(at.Y / 16f)].WallType == WallID.None);

    private static float Roll(float from, float to) => Main.rand.NextFloat(from, to);

    private static bool Chance(float of) => Main.rand.NextFloat() < of;

    private static byte Any => (byte)Main.rand.Next(256);

    private static Color Between(Color one, Color other) => Color.Lerp(one, other, Main.rand.NextFloat());

    private static Vector2 Around(float speed) => Main.rand.NextVector2Unit() * speed;

    private static Color LightAt(Vector2 at) => Lighting.GetColor((int)(at.X / 16f), (int)(at.Y / 16f));

    /// <summary>
    ///     Adds a mote somewhere on the screen, about this many times per second.
    /// </summary>
    private static void Drop(float perSecond, bool outside, Mote mote)
    {
        if (!Chance(perSecond / 60f))
            return;
        var view = View;
        // From the side the wind comes from, so there are always some coming in
        var lead = outside ? -Main.windSpeedCurrent * 220f : 0f;
        mote.At = new Vector2(Roll(view.Left - 60f, view.Right + 60f) + lead, Roll(view.Top - 30f, view.Bottom));
        mote.Seed = Any;
        if (Open(mote.At, outside))
            Air.Add(mote);
    }

    // What's in the air of each place
    private static void Breathe(Player player, bool outside, float amount)
    {
        var wind = Main.windSpeedCurrent;
        if (player.ZoneUnderworldHeight)
        {
            Drop(14f * amount, false, new Mote { Look = Look.Glow, Move = new Vector2(Roll(-0.4f, 0.4f), Roll(-1.6f, -0.6f)), Sway = 0.5f, Length = Roll(120f, 220f), Color = Between(new Color(255, 120, 40), new Color(255, 210, 90)), Light = true });
            Drop(5f * amount, false, new Mote { Look = Look.Flame, Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-1.2f, -0.5f)), Sway = 0.4f, Length = Roll(50f, 90f), Color = Between(new Color(255, 90, 30), new Color(255, 190, 60)), Light = true });
            return;
        }

        if (outside)
            BreatheOutside(player, wind, Math.Abs(wind), amount);
        else
        {
            // Dust in the light of torches, and what grows down there
            Drop(9f * amount, false, new Mote { Look = Look.Dot, Move = Around(Roll(0.05f, 0.25f)), Sway = 0.15f, Length = Roll(160f, 300f), Size = 1.1f, Color = new Color(230, 224, 210) * 0.75f });
            if (player.ZoneGlowshroom)
                Spores(amount * 1.6f, false, new Color(90, 140, 255));
            else if (player.ZoneJungle)
                Spores(amount * 0.8f, false, new Color(150, 255, 120));
            else if (player.ZoneSnow)
                Drop(6f * amount, false, new Mote { Look = Look.Star, Length = Roll(40f, 80f), Color = new Color(170, 226, 255) * 0.75f });
            else if (player.ZoneHallow)
                Drop(6f * amount, false, new Mote { Look = Look.Star, Length = Roll(40f, 80f), Color = Between(new Color(255, 160, 240), new Color(170, 210, 255)), Light = true });
        }

        if (Main.GameUpdateCount % 5 == 0)
            Water(outside, amount);
    }

    private static void BreatheOutside(Player player, float wind, float gale, float amount)
    {
        if (player.ZoneSnow)
        {
            Drop(5f * amount, true, new Mote { Look = Look.Flake, Move = new Vector2(Roll(-0.3f, 0.3f), Roll(0.3f, 0.8f)), Sway = 0.5f, Length = Roll(220f, 380f), Color = new Color(220, 244, 255) * 0.8f, Light = true });
            Drop(3f * amount, true, new Mote { Look = Look.Star, Length = Roll(40f, 80f), Color = new Color(190, 232, 255) * 0.7f, Light = true });
        }
        else if (player.ZoneDesert)
        {
            Drop((4f + 60f * gale) * amount, true, new Mote { Look = Look.Line, Move = new Vector2((wind >= 0f ? 1f : -1f) * Roll(2f, 3.4f + 7f * gale), Roll(-0.2f, 0.3f)), Length = Roll(40f, 80f), Color = new Color(236, 204, 140) * 0.5f });
            Drop(5f * amount, true, new Mote { Look = Look.Dot, Move = new Vector2(wind * 2f, Roll(-0.3f, 0.1f)), Sway = 0.3f, Length = Roll(120f, 220f), Size = 1.2f, Color = new Color(255, 230, 170) * 0.7f });
        }
        else if (player.ZoneCorrupt || player.ZoneCrimson)
        {
            var red = player.ZoneCrimson;
            Drop(9f * amount, true, new Mote { Look = Look.Wisp, Move = new Vector2(Roll(-0.3f, 0.3f), Roll(-0.9f, -0.3f)), Sway = 0.5f, Spin = 0.12f, Length = Roll(90f, 160f), Color = red ? new Color(255, 70, 70) * 0.45f : new Color(170, 90, 255) * 0.5f, Light = true });
            Drop(11f * amount, true, new Mote { Look = Look.Dot, Move = new Vector2(Roll(-0.2f, 0.2f), Roll(-0.7f, -0.2f)), Sway = 0.4f, Length = Roll(120f, 200f), Size = 1.3f, Color = red ? new Color(255, 110, 90) : new Color(190, 130, 255), Light = true });
        }
        else if (player.ZoneGlowshroom)
            Spores(amount * 1.6f, true, new Color(90, 140, 255));
        else
        {
            var jungle = player.ZoneJungle;
            var hallow = player.ZoneHallow;
            // Leaves, more of them the harder it blows, and a few petals
            Drop((3f + 26f * gale) * amount * (player.ZoneBeach ? 0.25f : 1f), true, new Mote
            {
                Look = hallow || Chance(jungle ? 0.33f : 0.2f) ? Look.Petal : Look.Leaf, Move = new Vector2(wind * Roll(1.6f, 3f), Roll(0.35f, 0.8f)), Sway = 0.8f, Spin = Roll(0.05f, 0.13f), Length = Roll(300f, 460f),
                Color = hallow ? Between(new Color(255, 170, 230), new Color(190, 200, 255)) : jungle ? Between(new Color(60, 180, 80), new Color(255, 130, 170)) : Between(new Color(72, 172, 76), new Color(232, 190, 84))
            });
            if (hallow)
                Drop(5f * amount, true, new Mote { Look = Look.Star, Move = new Vector2(0f, Roll(-0.3f, 0.1f)), Length = Roll(50f, 90f), Color = Between(new Color(255, 170, 240), new Color(170, 220, 255)), Light = true });
            if (jungle)
                Spores(amount * 0.7f, true, new Color(150, 255, 120));
            if (Main.dayTime && !Main.raining)
                Drop(4f * amount, true, new Mote { Look = Look.Dot, Move = new Vector2(wind * 0.8f, Roll(-0.25f, 0.1f)), Sway = 0.35f, Length = Roll(140f, 240f), Size = 1.2f, Color = new Color(255, 242, 190) * 0.8f, Light = true });
            if (!Main.dayTime && !Main.raining && !player.ZoneBeach && !Main.bloodMoon)
                Fireflies(amount);
        }

        if (player.ZoneGraveyard)
            Drop(4f * amount, true, new Mote { Look = Look.Puff, Move = new Vector2(wind * 0.6f + Roll(-0.2f, 0.2f), Roll(-0.2f, 0.05f)), Length = Roll(140f, 220f), Size = 3f, Color = new Color(150, 160, 176) * 0.28f });
    }

    private static void Spores(float amount, bool outside, Color color)
        => Drop(12f * amount, outside, new Mote { Look = Look.Glow, Move = new Vector2(Roll(-0.2f, 0.2f), Roll(-0.6f, -0.2f)), Sway = 0.4f, Length = Roll(180f, 320f), Color = color, Light = true });

    private static void Fireflies(float amount)
    {
        if (!Chance(5f * amount / 60f))
            return;
        var view = View;
        var at = new Vector2(Roll(view.Left, view.Right), 0f);
        at.Y = GroundUnder(at.X, view.Top, view.Bottom) - Roll(12f, 130f);
        if (at.Y > view.Top && Open(at, true))
            Air.Add(new Mote { Look = Look.Glow, At = at, Move = Around(Roll(0.2f, 0.5f)), Curl = Roll(-0.03f, 0.03f), Length = Roll(220f, 420f), Color = Between(new Color(170, 255, 90), new Color(255, 236, 110)), Light = true, Seed = Any });
    }

    private static float GroundUnder(float x, float top, float bottom)
    {
        var column = (int)(x / 16f);
        for (var y = (int)(top / 16f); y < bottom / 16f; y++)
        {
            if (WorldGen.InWorld(column, y, 2) && WorldGen.SolidTile(column, y))
                return y * 16f;
        }

        return bottom;
    }

    // Light dancing on the water, and bubbles coming up from under it
    private static void Water(bool outside, float amount)
    {
        if (!Chance(amount))
            return;
        var view = View;
        var column = (int)(Roll(view.Left, view.Right) / 16f);
        if (!FindWater(column, view.Top / 16, view.Bottom / 16, outside, out var top, out var depth))
            return;
        var surface = (top + 1) * 16f - Main.tile[column, top].LiquidAmount / 16f;
        var light = Lighting.Brightness(column, top - 1);
        if (light > 0.15f)
            Air.Add(new Mote { Look = Look.Star, At = new Vector2(column * 16f + Roll(0f, 16f), surface + Roll(-1f, 5f)), Length = Roll(24f, 50f), Color = (Main.dayTime ? new Color(255, 252, 226) : new Color(170, 206, 255)) * Math.Min(1f, light), Light = true, Seed = (byte)Main.rand.Next(3) });
        if (depth < 4 || !Chance(0.25f))
            return;
        var from = surface + Roll(30f, depth * 16f - 6f);
        for (var i = 0; i < Main.rand.Next(1, 4); i++)
        {
            var rise = Roll(0.6f, 1.1f);
            Air.Add(new Mote { Look = Look.Bubble, At = new Vector2(column * 16f + Roll(0f, 16f), from), Move = new Vector2(0f, -rise), Sway = 0.3f, Age = -i * 9f, Length = (from - surface) / rise, Color = new Color(190, 232, 255) * 0.75f, Seed = Any });
        }
    }

    /// <summary>
    ///     The first open water from the top of the screen down.
    /// </summary>
    /// <param name="top">Its first tile.</param>
    /// <param name="depth">How many tiles of water, as far as the screen goes.</param>
    private static bool FindWater(int column, int from, int to, bool outside, out int top, out int depth)
    {
        (top, depth) = (0, 0);
        for (var y = from; y < to; y++)
        {
            if (!WorldGen.InWorld(column, y, 3))
                continue;
            var tile = Main.tile[column, y];
            if (outside && Solid(new Vector2(column * 16f, y * 16f)))
                return false;
            if (tile.LiquidAmount < 60)
                continue;
            if (tile.LiquidType != LiquidID.Water || Main.tile[column, y - 1].LiquidAmount > 0 || Solid(new Vector2(column * 16f, (y - 1) * 16f)))
                return false;
            top = y;
            while (y + depth < to + 12 && WorldGen.InWorld(column, y + depth, 3) && Main.tile[column, y + depth].LiquidAmount > 200 && !Solid(new Vector2(column * 16f, (y + depth) * 16f)))
                depth++;
            return true;
        }

        return false;
    }

    private static void UpdateGusts(Player player, bool outside, float amount)
    {
        var gale = Math.Abs(Main.windSpeedCurrent);
        for (var i = Gusts.Count - 1; i >= 0; i--)
        {
            Gusts[i].Head += 7f + 5f * gale;
            if (Gusts[i].Head > LifePaint.GustWay + LifePaint.GustTail)
                Gusts.RemoveAt(i);
        }

        if (!outside || gale < 0.12f || Gusts.Count >= 6 || !Chance((gale * 0.02f + 0.001f) * amount))
            return;
        var view = View;
        var way = Main.windSpeedCurrent > 0f ? 1 : -1;
        var from = new Vector2(Roll(view.Left, view.Right) - way * 300f, 0f);
        from.Y = GroundUnder(from.X + way * 400f, view.Top, view.Bottom) - Roll(50f, 300f);
        if (!Open(from + new Vector2(way * 300f, 0f), true))
            return;
        var color = player.ZoneDesert ? new Color(255, 226, 160) : player.ZoneSnow ? new Color(236, 248, 255) : new Color(222, 244, 255);
        Gusts.Add(new Gust { From = from, Way = way, Seed = Main.rand.Next(1000), Color = color * (Main.dayTime ? 0.55f : 0.34f) });
    }

    // In the dark, something looks back
    private static void UpdateEyes(Player player, bool outside, float amount)
    {
        for (var i = Eyes.Count - 1; i >= 0; i--)
        {
            var eyes = Eyes[i];
            // Light and company send them away
            if (Lighting.Brightness((int)(eyes.At.X / 16f), (int)(eyes.At.Y / 16f)) > 0.24f || player.DistanceSQ(eyes.At) < 150f * 150f)
                eyes.Age = Math.Max(eyes.Age, eyes.Length - 8f);
            if (++eyes.Age >= eyes.Length)
                Eyes.RemoveAt(i);
        }

        if (outside || player.ZoneUnderworldHeight || Eyes.Count >= 4 || !Chance(amount / 110f))
            return;
        var view = View;
        for (var tries = 0; tries < 12; tries++)
        {
            var at = new Vector2(Roll(view.Left + 40f, view.Right - 40f), Roll(view.Top + 40f, view.Bottom - 40f));
            if (Solid(at) || Solid(at + new Vector2(16f, 0f)) || Solid(at - new Vector2(16f, 0f)) || player.DistanceSQ(at) < 260f * 260f || Lighting.Brightness((int)(at.X / 16f), (int)(at.Y / 16f)) > 0.05f)
                continue;
            Eyes.Add(new Pair { At = at, Length = Roll(150f, 330f), Seed = Main.rand.Next(100), Color = Main.rand.Next(3) switch { 0 => new Color(255, 80, 84), 1 => new Color(255, 214, 90), _ => new Color(208, 130, 255) } });
            return;
        }
    }

    private static void DrawAir(On_Main.orig_DrawDust orig, Main self)
    {
        if (!Main.gameMenu && !CaptureManager.Instance.IsCapturing && Air.Count + Gusts.Count + Eyes.Count + Swimmers.Count > 0)
        {
            BattleLook.PaintWorld(Main.spriteBatch, batch =>
            {
                MoveShows.Prepare();
                DrawSwimmers(batch);
                foreach (var eyes in Eyes)
                {
                    // They open, blink now and then and close
                    var open = Math.Min(Math.Min(1f, eyes.Age / 10f), Math.Min(1f, (eyes.Length - eyes.Age) / 8f));
                    var blink = (eyes.Age + eyes.Seed) % 97f;
                    LifePaint.Eyes(batch, eyes.At, blink < 6f ? Math.Min(open, Math.Abs(blink - 3f) / 3f) : open, Main.LocalPlayer.Center.X - eyes.At.X, eyes.Color);
                }

                Air.Draw(batch, 1f, LightAt);
                foreach (var gust in Gusts)
                    LifePaint.Gust(batch, gust.From, gust.Head, gust.Way, gust.Seed, gust.Color);
            });
        }

        orig(self);
    }
}
