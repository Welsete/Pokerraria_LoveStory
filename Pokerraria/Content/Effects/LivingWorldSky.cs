using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameContent.Events;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Effects;

namespace Pokerraria.Content.Effects;

// What goes on far away, between the mountains and the trees: Pokémon crossing the sky, lightning, a tornado in a storm,
// and now and then, very seldom, one of the legendary ones
public sealed partial class LivingWorld
{
    private const string SkyKey = "Pokerraria:LivingWorld";

    /// <summary>
    ///     A group crossing the sky. Its places are in the background's pixels.
    /// </summary>
    private sealed class Flight
    {
        public string Who; // Null for birds too far away to tell
        public int Count = 1, Way, Seed, Scale = 2;
        public float Speed, Gone, Height, Bob, Anchor;
        public int Element = -1; // What a legendary one leaves behind, or -1
        public Vector2? Seen; // Where a legendary one was drawn last
    }

    private sealed class Strike
    {
        public float X, Age;
        public int Seed;
    }

    /// <summary>
    ///     A tornado far away.
    /// </summary>
    private sealed class Twister
    {
        public float X, Speed, Age, Length, Anchor;
        public bool Sand;
    }

    private const float StrikeLength = 26f;

    private static readonly Motes Trails = new(200);
    private static readonly List<Flight> Flights = [];
    private static readonly List<Strike> Strikes = [];
    private static Twister _twister;
    private static int _nextFlight = FirstFlight;
    private static float _rays, _flash;

    private const int FirstFlight = 60 * 12;

    private static void ClearSky()
    {
        Trails.Clear();
        Flights.Clear();
        Strikes.Clear();
        _twister = null;
        _nextFlight = FirstFlight;
        _rays = _flash = 0f;
    }

    // How big the background is in its own pixels. While it's being drawn the game has the screen's size be this one, but
    // not while it updates
    private static Vector2 Backdrop => new Vector2(Main.screenWidth, Main.screenHeight) / Main.ForcedMinimumZoom;

    private static bool AnythingFar => Flights.Count > 0 || Strikes.Count > 0 || Trails.Count > 0 || _twister != null || _rays > 0f;

    private static void UpdateSky(Player player, bool outside)
    {
        for (var i = Flights.Count - 1; i >= 0; i--)
        {
            var flight = Flights[i];
            flight.Gone += flight.Speed;
            if (flight.Element >= 0 && flight.Seen is { } at)
            {
                Elements.Trail(Trails, flight.Element, at - new Vector2(flight.Way * 14f * flight.Scale, 0f), new Vector2(flight.Way * flight.Speed, 0f), 1.4f);
                if (flight.Element == Elements.Electric && Main.rand.NextBool(70))
                    Strikes.Add(new Strike { X = at.X + Roll(-60f, 60f), Seed = Main.rand.Next(1000) });
            }

            if (flight.Gone > Backdrop.X + 700f + flight.Count * 60f)
                Flights.RemoveAt(i);
        }

        // A bolt each time the sky lights up
        if (Main.lightning > _flash && _flash < 0.05f && outside)
            Strikes.Add(new Strike { X = Roll(0.08f, 0.92f) * Backdrop.X, Seed = Main.rand.Next(1000) });
        _flash = Main.lightning;
        for (var i = Strikes.Count - 1; i >= 0; i--)
        {
            if (++Strikes[i].Age >= StrikeLength)
                Strikes.RemoveAt(i);
        }

        UpdateTwister();
        Trails.Update();

        // Early and late, when it's clear
        var low = Main.dayTime ? Math.Max(1f - (float)Main.time / 9000f, 1f - (54000f - (float)Main.time) / 9000f) : 0f;
        var rays = outside && !Main.raining && Main.cloudAlpha < 0.2f ? MathHelper.Clamp(low, 0f, 1f) : 0f;
        _rays += MathHelper.Clamp(rays - _rays, -0.004f, 0.004f);

        if (outside && Flights.Count < 2 && --_nextFlight <= 0)
        {
            _nextFlight = Main.rand.Next(60 * 25, 60 * 70);
            if (_twister == null && Stormy(player) && Main.rand.NextBool(3))
                Tornado(player);
            else if (!Legend(player, false))
                Flock(player);
        }

        if (AnythingFar && !SkyManager.Instance[SkyKey].IsActive())
            SkyManager.Instance.Activate(SkyKey);
    }

    private static bool Stormy(Player player) => (Main.raining && Math.Abs(Main.windSpeedCurrent) > 0.45f) || (Sandstorm.Happening && player.ZoneDesert);

    /// <summary>
    ///     A tornado passes far away.
    /// </summary>
    public static void Tornado(Player player)
        => _twister = new Twister { X = Roll(0.2f, 0.8f) * Backdrop.X, Speed = (Main.windSpeedCurrent < 0f ? -1f : 1f) * Roll(0.25f, 0.5f), Length = Roll(60f * 28f, 60f * 45f), Anchor = Main.screenPosition.X, Sand = player.ZoneDesert };

    // Where a tornado stands: low enough for the near hills to hide its foot
    private static Vector2 Foot(Twister twister, float height) => new(twister.X - (Main.screenPosition.X - twister.Anchor) * 0.05f, height * 0.44f);

    private static void UpdateTwister()
    {
        if (_twister is not { } twister)
            return;
        twister.X += twister.Speed;
        if (++twister.Age >= twister.Length)
        {
            _twister = null;
            return;
        }

        // A cloud of dust hides where it touches the ground
        var foot = Foot(twister, Backdrop.Y);
        if (Main.GameUpdateCount % 2 == 0)
            Trails.Add(new Mote { Look = Look.Puff, At = foot + new Vector2(Roll(-46f, 46f), Roll(-14f, 12f)), Move = new Vector2(Roll(-1f, 1f), Roll(-0.4f, 0.1f)), Length = Roll(40f, 70f), Size = 4f, Color = BattlePaint.Mix(twister.Sand ? new Color(210, 172, 112) : new Color(116, 124, 142), Main.ColorOfTheSkies, 0.3f) * (0.6f * Grown(twister)), Seed = Any });
    }

    private static float Grown(Twister twister) => Math.Min(MathHelper.Clamp(twister.Age / 120f, 0f, 1f), MathHelper.Clamp((twister.Length - twister.Age) / 120f, 0f, 1f));

    /// <summary>
    ///     Someone ordinary crosses the sky: birds by day, bats and moths by night.
    /// </summary>
    public static void Flock(Player player)
    {
        var flight = new Flight { Way = Main.rand.NextBool() ? 1 : -1, Seed = Main.rand.Next(1000), Height = Roll(0.1f, 0.3f), Speed = Roll(1.5f, 2.2f), Bob = 6f, Anchor = Main.screenPosition.X };
        var dusk = Main.dayTime ? Main.time > 49000 : Main.time < 5000;
        if (Main.raining)
            (flight.Count, flight.Speed) = (Main.rand.Next(4, 8), 3f);
        else if (dusk && !player.ZoneBeach)
            (flight.Who, flight.Count, flight.Bob, flight.Speed) = (Main.rand.NextBool() ? "Zubat" : "Golbat", Main.rand.Next(6, 12), 18f, Roll(2.2f, 3f));
        else if (Main.dayTime)
        {
            var pick = Main.rand.Next(10);
            if (player.ZoneDesert && pick < 3)
                (flight.Who, flight.Count) = ("Aerodactyl", Main.rand.Next(1, 3));
            else if (pick < 3)
                flight.Count = Main.rand.Next(7, 15);
            else if (pick < 7 || player.ZoneSnow || player.ZoneDesert || player.ZoneBeach)
                (flight.Who, flight.Count) = ("Fearow", Main.rand.Next(3, 8));
            else
                (flight.Who, flight.Count, flight.Height, flight.Speed, flight.Bob) = (player.ZoneJungle ? "Beedrill" : "Butterfree", Main.rand.Next(3, 8), Roll(0.26f, 0.4f), Roll(0.9f, 1.3f), 16f);
        }
        else if (player.ZoneGraveyard || player.ZoneCorrupt || Main.bloodMoon)
            (flight.Who, flight.Count, flight.Speed, flight.Bob) = (Main.rand.NextBool() ? "Haunter" : "Gastly", Main.rand.Next(2, 6), Roll(1f, 1.5f), 20f);
        else
            (flight.Who, flight.Count, flight.Bob) = (Main.rand.NextBool(3) ? "Venomoth" : "Zubat", Main.rand.Next(3, 9), 16f);
        // Some groups pass even farther away: smaller, slower and more of them
        if (flight.Who != null && Main.rand.NextBool(5, 12))
            (flight.Scale, flight.Count, flight.Speed, flight.Bob) = (1, flight.Count * 3 / 2 + 1, flight.Speed * 0.7f, flight.Bob * 0.6f);
        PokemonAnimations.Get(flight.Who); // Starts loading, to be ready when it comes into view
        Flights.Add(flight);
    }

    /// <summary>
    ///     Once in a very long while, one of the legendary ones passes, each in the weather that's its own. Only seen from
    ///     far away.
    /// </summary>
    /// <param name="now">Whatever the weather and the chances (test panel).</param>
    public static bool Legend(Player player, bool now)
    {
        (string Who, ushort Id, int Element)[] all =
        [
            ("Articuno", NationalDexID.Articuno, Elements.Ice), ("Zapdos", NationalDexID.Zapdos, Elements.Electric),
            ("Moltres", NationalDexID.Moltres, Elements.Fire), ("Mew", NationalDexID.Mew, Elements.Psychic)
        ];
        var pick = player.ZoneSnow ? 0 : Main.raining ? 1 : player.ZoneDesert || (Main.dayTime && Main.time > 46000) ? 2 : !Main.dayTime && Main.moonPhase == 0 ? 3 : -1;
        if (now && pick < 0)
            pick = Main.rand.Next(all.Length);
        if (pick < 0 || (!now && !Main.rand.NextBool(30)))
            return false;
        var mew = pick == 3;
        PokemonAnimations.Get(all[pick].Who);
        Flights.Add(new Flight
        {
            Who = all[pick].Who, Element = all[pick].Element, Way = Main.rand.NextBool() ? 1 : -1, Seed = Main.rand.Next(1000), Height = Roll(0.14f, 0.22f), Speed = mew ? 1.9f : 2.5f, Bob = mew ? 38f : 14f,
            Scale = mew ? 2 : 3, Anchor = Main.screenPosition.X
        });
        // Its cry, from very far
        SoundEngine.PlaySound(TerramonSoundID.GetCry(all[pick].Id, 0.09f) with { Pitch = -0.25f });
        return true;
    }

    private sealed class Far : CustomSky
    {
        // Both rows of mountains are done by this depth, and the trees come after it (see SkyRift)
        private const float PastTheMountains = 4.9f;

        private bool _active;

        public override void Update(GameTime gameTime)
        {
            if (!AnythingFar)
                _active = false;
        }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
        {
            if (maxDepth < PastTheMountains || minDepth >= PastTheMountains || Main.gameMenu || !AnythingFar || Main.screenPosition.Y > Main.worldSurface * 16.0 + 16.0 || CaptureManager.Instance.IsCapturing)
                return;
            var matrix = Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, matrix);
            DrawFar(spriteBatch);
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, matrix);
        }

        public override bool IsActive() => _active;

        public override void Activate(Vector2 position, params object[] args) => _active = true;

        public override void Deactivate(params object[] args) => _active = false;

        public override void Reset() => _active = false;
    }

    private static void DrawFar(SpriteBatch batch)
    {
        // The night of a battle covers all of it
        var shown = 1f - BattleStage.Night;
        if (shown <= 0f)
            return;
        BattleLook.Ready();
        MoveShows.Prepare();
        var time = Main.GlobalTimeWrappedHourly;
        if (_rays > 0f)
            LifePaint.Rays(batch, Main.screenWidth, Main.screenHeight, Main.screenPosition.X * 0.03f, time, Main.time < 27000 ? new Color(255, 226, 168) : new Color(255, 176, 120), _rays * shown);
        foreach (var strike in Strikes)
            DrawStrike(batch, strike, shown);
        if (_twister is { } twister)
        {
            var light = BattlePaint.Mix(twister.Sand ? new Color(214, 178, 118) : new Color(128, 140, 164), Main.ColorOfTheSkies, 0.28f);
            var other = BattlePaint.Mix(light, Color.White, 0.45f);
            for (var half = 0; half < 2; half++)
                PowerPaint.Tornado(batch, Foot(twister, Main.screenHeight), Main.screenHeight * 0.47f, 96f, Grown(twister) * shown, light, other, time * 0.55f, half == 1);
        }

        foreach (var flight in Flights)
            DrawFlight(batch, flight, time, shown);
        Trails.Draw(batch, 0.85f * shown);
    }

    // Two threads, one next to the other, that flicker and go
    private static void DrawStrike(SpriteBatch batch, Strike strike, float shown)
    {
        var flicker = shown * (strike.Age < 4f ? 1f : strike.Age < 7f ? 0.25f : strike.Age < 11f ? 0.9f : 1f - (strike.Age - 11f) / (StrikeLength - 11f));
        var from = new Vector2(strike.X + (BattlePaint.Hash(strike.Seed) - 0.5f) * 260f, -20f);
        var to = new Vector2(strike.X, Main.screenHeight * 0.64f);
        PowerPaint.Glow(batch, from, 420f, new Color(150, 170, 255), 0.4f * flicker);
        PowerPaint.Bolt(batch, from, to, strike.Seed, new Color(150, 176, 255), flicker, 2, 4);
        PowerPaint.Bolt(batch, from + new Vector2(26f, 0f), to + new Vector2(18f, 0f), strike.Seed + 7, new Color(196, 160, 255), flicker * 0.55f);
        PowerPaint.Glow(batch, to, 130f, new Color(190, 200, 255), 0.5f * flicker, 0.4f);
    }

    private static void DrawFlight(SpriteBatch batch, Flight flight, float time, float shown)
    {
        int width = Main.screenWidth, height = Main.screenHeight;
        // Far things take the color of the sky, and stand out from it: dark by day and pale by night
        var haze = Main.ColorOfTheSkies;
        var shape = Main.dayTime ? new Color(26, 30, 52) : new Color(112, 126, 178);
        var start = flight.Way > 0 ? -200f : width + 200f;
        var birds = flight.Who is null or "Fearow";
        var step = flight.Who == null ? 34f : 30f * flight.Scale;
        for (var i = 0; i < flight.Count; i++)
        {
            // Birds fly in a V, the rest each on its own
            var row = birds ? (i + 1) / 2 : i * 0.8f + BattlePaint.Hash(flight.Seed + i) * 0.7f;
            var side = birds ? (i % 2 == 0 ? row : -row) * 0.55f : (BattlePaint.Hash(flight.Seed + i * 3) - 0.5f) * 3f;
            var at = new Vector2(MathF.Round(start + flight.Way * (flight.Gone - row * step) - (Main.screenPosition.X - flight.Anchor) * 0.05f),
                MathF.Round(height * flight.Height + side * step * 0.62f + MathF.Sin(time * 1.5f + i * 1.7f + flight.Seed) * flight.Bob));
            if (at.X < -160f || at.X > width + 160f)
            {
                flight.Seen = null;
                continue;
            }

            if (flight.Who == null)
            {
                LifePaint.Bird(batch, at, time * 1.9f + i * 0.21f, 6, 2, flight.Way, BattlePaint.Mix(shape, haze, 0.12f) * (0.9f * shown));
                continue;
            }

            if (!Frame(flight.Who, i * 11, out var texture, out var source, out _))
                continue;
            var tint = BattlePaint.Mix(new Color(96, 108, 156), haze, flight.Scale > 1 && Main.dayTime ? 0.4f : 0.2f);
            if (flight.Element >= 0)
            {
                var light = Elements.Light(flight.Element);
                tint = BattlePaint.Mix(BattlePaint.Mix(haze, Color.White, 0.55f), light, 0.18f);
                PowerPaint.Glow(batch, at, 74f * flight.Scale, light, 0.34f * shown);
                flight.Seen = at;
            }

            batch.Draw(texture, at, source, tint * shown, 0f, source.Size() / 2f, flight.Scale, flight.Way > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }
}
