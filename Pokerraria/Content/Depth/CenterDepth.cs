using Pokerraria.Content.Configs;
using Pokerraria.Content.NPCs.Town;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core;
using Pokerraria.Helpers;
using Terraria.Audio;

namespace Pokerraria.Content.Depth;

/// <summary>
///     Puts the hall of the Pokémon Center (see <see cref="CenterHall" />) behind its blocks, lights it, and decides who's in
///     it. Only what this player sees changes. The option <see cref="ClientConfig.GymScenery" /> leaves a picture on the
///     walls instead.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class CenterDepth : ModSystem
{
    // From how much higher the hall is looked at than the middle of the screen: that's how the floor is seen
    private const float Lift = 170f;

    // Those who come when there's nobody in the PC
    private static readonly string[] Regulars = ["Pidgey", "Meowth", "Psyduck", "Rattata", "Growlithe", "Jigglypuff", "Oddish", "Vulpix", "Caterpie", "Sandshrew", "Poliwag", "Bulbasaur"];

    // Taller than this, they would bump into the lamps
    private const float Tallest = 78f;

    private static Backdrop _backdrop;
    private static CenterHall _hall;
    private static Rectangle[] _parts; // Where it's seen, in tiles from the corner of the picture
    private static int _away = 9999; // Ticks since someone was near
    private static int _side; // Which side of the doors the player is on
    private static int _walkerIn = 5400, _walker; // Ticks until someone stops on the other side of the street, and since
    private static float _hourGoal = 9.12f;
    private static int _hourIn = 1500;

    /// <summary>
    ///     How much the light of each door is stirred, 1 when someone has just gone through it.
    /// </summary>
    internal static readonly float[] Stirred = new float[2];

    internal static bool Seen => ClientConfig.Instance.GymScenery && _hall != null;

    /// <summary>
    ///     How strong the light its blocks give is: its sign and its lamps breathe a little, and beat with the heart.
    /// </summary>
    internal static float LitAt(int x) => _hall == null ? 0.8f : MathHelper.Clamp(0.72f + 0.28f * _hall.Beat, 0f, 1f);

    private static Rectangle Area
    {
        get
        {
            var tiles = PokemonCenterSystem.Frame;
            return new Rectangle(tiles.X * 16, tiles.Y * 16, tiles.Width * 16, tiles.Height * 16);
        }
    }

    // Where the middle of the hall's floor is in the world
    private static Vector2 Origin => new((PokemonCenterSystem.Frame.X + PokemonCenterBuilder.Width / 2) * 16f, (PokemonCenterSystem.Frame.Y + PokemonCenterBuilder.FloorRow) * 16f);

    public override void Load()
    {
        On_Main.CheckMonoliths += Prepare;
        On_Main.DoDraw_WallsAndBlacks += DrawBehind;
    }

    public override void Unload() => Main.QueueMainThreadAction(() =>
    {
        _hall?.Dispose();
        _backdrop?.Dispose();
        (_hall, _backdrop) = (null, null);
    });

    public override void ClearWorld()
    {
        (_away, _side, _walkerIn, _walker) = (9999, 0, 5400, 0);
        Stirred[0] = Stirred[1] = 0f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || PokemonCenterSystem.Frame is not { IsEmpty: false } area)
            return;
        var player = Main.LocalPlayer;
        var tile = player.Center.ToTileCoordinates();
        _away++;
        if (tile.X < area.Left - 110 || tile.X > area.Right + 110 || tile.Y < area.Top - 90 || tile.Y > area.Bottom + 90)
            return;
        Lights(area);
        Doors(player);
        if (!ClientConfig.Instance.GymScenery)
            return;
        if (_hall == null)
        {
            var glow = Backdrop.Picture("Effects/Glow");
            _backdrop ??= new Backdrop(new Diorama(Main.instance.GraphicsDevice, Backdrop.Picture("Center/Stuff")) { Haze = new Color(62, 52, 112), HazeFrom = 1300f, HazeTo = 9000f }, Lift);
            _parts = PokemonCenterBuilder.Hollow();
            _hall = new CenterHall(Main.instance.GraphicsDevice, new CenterView(Backdrop.Picture("Center/Sky"), Backdrop.Picture("Center/City"), Backdrop.Picture("Center/CityGlow"), Backdrop.Picture("LoveStory/Aurora"), Backdrop.Picture("LoveStory/Rift"), glow, Backdrop.Picture("LoveStory/Echo")), glow);
            _hall.Guests.Find = Picture;
        }

        // Someone else is there each time they come back
        if (_away > 60 * 40)
            Invite(player);
        _away = 0;
        _hall.Time += 1f / 60f;
        var inside = PokemonCenterSystem.Contains(tile.X, tile.Y);
        var healing = HealingMachine.Busy;
        _hall.Dim = MathHelper.Lerp(_hall.Dim, healing ? 1f : 0f, 0.05f);
        // A heart at rest, or the light of the balls
        var rest = MathF.Pow(Math.Max(0f, MathF.Sin(_hall.Time * 2.6f)), 6f) * 0.16f + 0.10f;
        _hall.Beat = MathHelper.Lerp(_hall.Beat, healing ? Math.Max(rest, HealingMachine.Shine) : rest, 0.25f);
        _hall.Guests.Update(healing && HealingMachine.Shine > 0.2f, inside ? player.Center.X - Origin.X : null);
        Tick();
        Walker(player, inside);
    }

    // It's always the same time, give or take
    private static void Tick()
    {
        if (--_hourIn <= 0)
            (_hourGoal, _hourIn) = (9.12f + Main.rand.NextFloat(-0.25f, 0.12f), Main.rand.Next(900, 3600));
        _hall.Hour += Math.Clamp(_hourGoal - _hall.Hour, -0.0022f, 0.0007f);
    }

    // Now and then someone in a hood stops on the other side of the street, looks at the door and raises a hand
    private static void Walker(Player player, bool inside)
    {
        const int takes = 620;
        ref var walker = ref _hall.View.Walker;
        if (_walker == 0)
        {
            walker.Shown = 0f;
            if (!inside || HealingMachine.Busy || --_walkerIn > 0)
                return;
            (_walker, _walkerIn) = (1, Main.rand.Next(60 * 60 * 6, 60 * 60 * 14));
            walker.X = player.Center.X > Origin.X ? -100f : 149f; // Where there's no tree in the way
        }

        var t = ++_walker;
        walker.Shown = MathHelper.Clamp(Math.Min(t / 90f, (takes - t) / 70f), 0f, 1f) * 0.92f;
        walker.Right = player.Center.X - Origin.X > walker.X;
        walker.Doing = t is > 260 and < 420 ? 1 : 0;
        if (t >= takes)
            _walker = 0;
    }

    /// <summary>
    ///     Calls the one across the street, for tests.
    /// </summary>
    internal static void CallWalker() => _walkerIn = 1;

    private static void Invite(Player player)
    {
        var pick = new List<(string, PokemonData)>();
        var kept = player.Pokerraria().GetPC().Boxes.SelectMany(box => Enumerable.Range(0, PCBox.Capacity).Select(i => box[i])).Where(data => data?.Schema != null && Fits(data.Schema.Identifier, data)).ToList();
        while (kept.Count > 0 && pick.Count < CenterGuests.Room)
        {
            var i = Main.rand.Next(kept.Count);
            pick.Add((kept[i].Schema.Identifier, kept[i]));
            kept.RemoveAt(i);
        }

        // It's never empty
        foreach (var who in Regulars.OrderBy(_ => Main.rand.Next()))
        {
            if (pick.Count >= 6)
                break;
            if (Fits(who, null))
                pick.Add((who, null));
        }

        _hall.Guests.Fill(pick, Main.rand.Next(9999));
    }

    private static bool Fits(string who, PokemonData data)
        => PokemonAnimations.Get(who, data) is { } set && set.Anims.TryGetValue(PokemonAnimState.Idle, out var anim) && anim.FrameHeight * set.WorldScale * 0.62f < Tallest;

    private static bool Picture(CenterGuests.Guest guest, PokemonAnimState doing, float tick, out Texture2D picture, out Rectangle from, out Vector2 foot, out float size)
    {
        var set = PokemonAnimations.Get(guest.Who, guest.Data);
        size = set?.WorldScale ?? 1f;
        return PokemonAnimations.TryGetMoment(set, doing, tick, false, guest.Data?.IsShiny ?? false, out picture, out from, out foot);
    }

    // The light of its lamps on whoever is in it
    private static void Lights(Rectangle area)
    {
        // They go down and light up along with the heart
        var dim = Vector3.Lerp(new Vector3(0.92f, 0.84f, 0.86f), Vector3.Lerp(new Vector3(0.46f, 0.40f, 0.62f), new Vector3(1f, 0.74f, 0.80f), _hall?.Beat ?? 0f), _hall?.Dim ?? 0f);
        var floor = area.Y + PokemonCenterBuilder.FloorRow;
        for (var x = area.X + PokemonCenterBuilder.Left - 1; x < area.X + PokemonCenterBuilder.Right + 2; x += 6)
        {
            for (var y = floor - 2; y > area.Y + 10; y -= 7)
            {
                if (!Main.tile[x, y].HasTile || !Main.tileSolid[Main.tile[x, y].TileType])
                    Lighting.AddLight(x, y, dim.X, dim.Y, dim.Z);
            }
        }
    }

    // The way in is a curtain of light: it waves when someone goes through
    private static void Doors(Player player)
    {
        for (var i = 0; i < 2; i++)
            Stirred[i] = Math.Max(0f, Stirred[i] - 1f / 70f);
        var area = Area;
        var floor = Origin.Y;
        var side = 0;
        for (var i = 0; i < 2; i++)
        {
            var x = DoorAt(i, area);
            if (player.Bottom.Y > floor - 90f && player.Bottom.Y < floor + 20f && MathF.Abs(player.Center.X - x) < 160f)
                side = (i == 0 ? 1 : 3) + (player.Center.X > x ? 1 : 0);
        }

        if (side != 0 && _side != 0 && side != _side && (side + 1) / 2 == (_side + 1) / 2)
        {
            var i = (side - 1) / 2;
            Stirred[i] = 1f;
            var way = side == 2 || side == 3;
            SoundEngine.PlaySound(TerramonSoundID.CenterDoor with { Pitch = way ? 0f : -0.18f }, player.Center);
        }

        if (side != 0)
            _side = side;
    }

    internal static float DoorAt(int i, Rectangle area) => area.X + (i == 0 ? PokemonCenterBuilder.Left + 1 : PokemonCenterBuilder.Right - 1) * 16f;

    private static void Prepare(On_Main.orig_CheckMonoliths orig)
    {
        orig();
        if (_hall != null && !PokemonCenterSystem.Frame.IsEmpty)
            _backdrop.Paint(Area, Origin, _hall.Draw);
    }

    private static void DrawBehind(On_Main.orig_DoDraw_WallsAndBlacks orig, Main self)
    {
        orig(self);
        if (_hall == null || !_backdrop.Painted)
            return;
        var area = PokemonCenterSystem.Frame;
        _backdrop.Show(_parts.Select(part => new Rectangle((area.X + part.X) * 16, (area.Y + part.Y) * 16, part.Width * 16, part.Height * 16)));
    }

    // The curtains of light of the two doors
    public override void PostDrawTiles()
    {
        if (Main.gameMenu || PokemonCenterSystem.Frame.IsEmpty)
            return;
        var area = Area;
        if (!new Rectangle((int)Main.screenPosition.X - 100, (int)Main.screenPosition.Y - 100, Main.screenWidth + 200, Main.screenHeight + 200).Intersects(area))
            return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        var pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
        var time = Main.GlobalTimeWrappedHourly;
        for (var i = 0; i < 2; i++)
        {
            var x = DoorAt(i, area) - Main.screenPosition.X;
            var foot = Origin.Y - Main.screenPosition.Y;
            var stir = Stirred[i];
            const int tall = 76;
            for (var y = 0; y < tall; y += 2)
            {
                var up = y / (float)tall;
                var wave = MathF.Sin(up * 9f + time * 3.1f + i) * (1.5f + 9f * stir * MathF.Sin(up * MathF.PI)) + MathF.Sin(up * 23f - time * 7f) * 5f * stir;
                var hue = 0.5f + 0.5f * MathF.Sin(up * 4f + time * 0.9f + i * 2f);
                var tint = Color.Lerp(new Color(110, 255, 206), new Color(168, 124, 255), hue) * ((0.34f + 0.4f * stir) * (0.55f + 0.45f * MathF.Sin(up * MathF.PI)));
                var at = 2 * (int)MathF.Round((x + wave) / 2f);
                batch.Draw(pixel, new Rectangle(at - 1, (int)foot - y - 2, 2, 2), new Rectangle(0, 0, 1, 1), tint * 1.5f);
                batch.Draw(pixel, new Rectangle(at - 5, (int)foot - y - 2, 10, 2), new Rectangle(0, 0, 1, 1), tint * 0.32f);
                batch.Draw(pixel, new Rectangle(at - 13, (int)foot - y - 2, 26, 2), new Rectangle(0, 0, 1, 1), tint * 0.13f);
            }
        }

        batch.End();
    }
}
