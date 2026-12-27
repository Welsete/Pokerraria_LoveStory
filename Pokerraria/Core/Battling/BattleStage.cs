using ReLogic.Content;
using Pokerraria.Content.Configs;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.LoveStory;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Projectiles;
using Pokerraria.Content.Scenes;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Showdown.NET.Definitions;
using Terraria.Audio;
using Terraria.Graphics;
using Terraria.Graphics.CameraModifiers;
using Terraria.Graphics.Capture;
using Terraria.Graphics.Effects;
using Terraria.Localization;

namespace Pokerraria.Core.Battling;

/// <summary>
///     The stage of the local player's battle: while it lasts, the sky turns into the LoveStory's night with its aurora,
///     the camera moves closer and leans in with the attacks, and circles of light, impacts and numbers follow what the
///     battle shows (see <see cref="BattlePlayback" />, which calls it). Only this player sees it and nothing in the world
///     changes. The drawing itself is in <see cref="BattleFx" />.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BattleStage : ModSystem
{
    /// <summary>
    ///     How the battle ended for the local player (each one has its banner).
    /// </summary>
    public enum Outcome { Won, Lost, Caught }

    private const string SkyKey = "Pokerraria:BattleStage";

    // The night comes at once (behind the opening) and lifts little by little once the battle is over (ticks)
    private const int DawnTime = 50;
    private const int ZoomOutTime = 36;

    internal static readonly BattleFx Fx = new();

    private static Asset<Texture2D> _aurora;
    private static bool _open;
    private static float _night;

    /// <summary>
    ///     How much of the battle's night covers the sky, 0 to 1.
    /// </summary>
    internal static float Night => _night;

    /// <summary>
    ///     Whether the local player's battle is on, with its stage set.
    /// </summary>
    internal static bool Open => _open;

    private static float _close; // 0 with the player's own zoom, 1 with the battle's
    private static float _rush; // How far the opening has pushed the camera in, 0 to 1
    private static IBattleProvider _host; // Who it's against, also for the moment after it ends
    private static float _zoomTarget = 1f;
    private static float _zoom = 2f, _zoomWanted = 2f;

    public override void Load()
    {
        _aurora = ModContent.Request<Texture2D>("Pokerraria/Assets/LoveStory/Aurora");
        SkyManager.Instance[SkyKey] = new Sky();
        On_Main.DoDraw_DrawNPCsOverTiles += DrawBehindPokemon;
        On_Main.DrawSunAndMoon += HideSun;
    }

    public override void Unload()
    {
        _aurora = null;
        BattleLook.Forget();
        BattleShell.Forget();
        Content.GUI.OldFont.Forget();
        // The game keeps every sky it's given: take ours back, so nothing of the mod stays behind
        if (SkyManager.Instance[SkyKey] is not { } sky)
            return;
        SkyManager.Instance._activeSkies.Remove(sky);
        SkyManager.Instance._effects.Remove(SkyKey);
    }

    // Leaving the world too, or the night would stay up in the main menu
    public override void OnWorldUnload() => ClearWorld();

    public override void ClearWorld()
    {
        Fx.Clear();
        BattleShell.Clear();
        _open = false;
        _night = _close = _rush = 0f;
        _host = null;
    }

    /// <summary>
    ///     The light a Pokémon of the local player's battle is seen in: nearly its own colors, whatever the hour, the depth or
    ///     the place.
    /// </summary>
    internal static Color Lit(IBattleProvider whose, Color color)
    {
        if (_close <= 0f || whose == null || (whose != _host && whose != BattleClient.LocalClient?.Provider))
            return color;
        var clear = new Color(Math.Max(color.R, (byte)236), Math.Max(color.G, (byte)238), Math.Max(color.B, (byte)246), color.A);
        return Color.Lerp(color, clear, _close);
    }

    #region Opening and closing (called by BattleUI)

    /// <summary>
    ///     The battle was called: the camera starts pushing in.
    /// </summary>
    public static void Approach()
    {
        Fx.Clear();
        Fx.Own.Feet = Fx.Foe.Feet = Vector2.Zero;
        _zoomTarget = Math.Max(0.01f, Main.GameZoomTarget);
        _open = false;
        _close = _rush = 0f;
    }

    /// <summary>
    ///     How far the opening is, from 0 to 1 when it covers the screen.
    /// </summary>
    public static void Rush(float progress) => _rush = ClientConfig.Instance.ReducedMotion ? 0f : progress;

    /// <summary>
    ///     The screen is covered: the stage is set behind it.
    /// </summary>
    public static void Set()
    {
        _open = true;
        _close = 1f;
        _rush = 0f;
        _host = BattleClient.LocalClient?.Foe;
        BattleGround.Take();
        _zoomWanted = _zoom = ZoomFor(0f);
        _night = NightWanted ? 1f : 0f;
    }

    /// <summary>
    ///     The night clears: both Pokémon are there, each in a column of light.
    /// </summary>
    public static void Reveal()
    {
        FindSpots();
        Fx.Rise(Fx.Own, Fx.Own.Color);
        Fx.Rise(Fx.Foe, Fx.Foe.Color);
        // The world settles down after being broken open
        ScreenWarp.Wave((Fx.Own.Middle + Fx.Foe.Middle) * 0.5f, 1.5f);
    }

    /// <summary>
    ///     The battle is over: everything goes back to how it was.
    /// </summary>
    public static void Clear()
    {
        _open = false;
        _rush = 0f;
        BattleGround.Leave();
    }

    #endregion

    #region What the battle shows (called by BattlePlayback)

    // Which of the two circles a side of the local player's battle has, or null for someone else's battle
    private static BattleFx.Spot SpotOf(BattleSide side)
    {
        var battle = BattleClient.LocalClient?.Battle;
        if (!_open || battle == null || side == null || battle.LocalSideIndex is not (var own and > 0))
            return null;
        return side == battle[own] ? Fx.Own : side == battle[3 - own] ? Fx.Foe : null;
    }

    private static BattleFx.Spot SpotOf(BattleField field, PokemonData mon)
    {
        if (field == null || mon == null || field != BattleClient.LocalClient?.Battle)
            return null;
        foreach (var side in (ReadOnlySpan<BattleSide>)[field.A, field.B])
        {
            for (var i = 0; side != null && i < side.Team.Length; i++)
            {
                if (side.Team[i].Data == mon)
                    return SpotOf(side);
            }
        }

        return null;
    }

    private static Color ColorOf(PokemonData mon) => mon?.Schema.Types is { Count: > 0 } types ? types[0].GetColor() : Color.White;

    public static void MoveUsed(BattleSide side, ushort moveId, bool still, int ticks)
    {
        if (SpotOf(side) is not { } spot || Pokerraria.DatabaseV2.GetMove(moveId) is not { } move)
            return;
        Fx.Attack(spot, move.Type.GetColor(), still ? 0 : ticks, !still && move.Category != MoveCategory.Status);
        if (spot == Fx.Foe && !still && GymDepth.Fighting && side.ActivePokemon.Data?.ID == NationalDexID.Onix)
            GymDepth.Answer(ticks);
    }

    /// <param name="moveId">The move that hit, or 0 for damage from something else.</param>
    /// <param name="from">What else it was ("Poison", "Recoil"...), if the battle says it.</param>
    /// <param name="last">Whether that left it with no HP.</param>
    internal static void HPLost(BattleSide side, int lost, ushort moveId, string from, BattleFx.Power power, bool last)
    {
        if (SpotOf(side) is not { } spot)
            return;
        BattleMood.Hurt(spot == Fx.Own, moveId != 0, from);
        if (moveId == 0)
        {
            Fx.Hurt(spot, from switch
            {
                "Poison" => new Color(196, 110, 255),
                "Burn" => new Color(255, 130, 60),
                "Sandstorm" => new Color(222, 188, 120),
                "Hail" => new Color(170, 230, 255),
                "LeechSeed" => new Color(130, 224, 110),
                "Confusion" => new Color(255, 214, 110),
                "Curse" or "Nightmare" => new Color(160, 120, 224),
                "StealthRock" or "Spikes" => new Color(206, 176, 132),
                "Trap" => new Color(255, 190, 130),
                _ => new Color(226, 226, 240)
            }, lost);
            SoundEngine.PlaySound(TerramonSoundID.BattleHitWeak);
            return;
        }

        var color = Pokerraria.DatabaseV2.GetMove(moveId)?.Type.GetColor() ?? Color.White;
        if (power == BattleFx.Power.Critical)
            color = Color.Lerp(color, BattlePaint.Gold, 0.6f);
        Fx.Hit(spot, color, lost, power);
        SoundEngine.PlaySound(power switch
        {
            BattleFx.Power.Weak => TerramonSoundID.BattleHitWeak,
            BattleFx.Power.Normal => TerramonSoundID.BattleHit,
            _ => TerramonSoundID.BattleHitStrong
        });
        // The air shakes with the blow, and a decisive one is seen in its negative first
        if (last || power == BattleFx.Power.Critical)
            ScreenWarp.Negative();
        var other = spot == Fx.Own ? Fx.Foe : Fx.Own;
        MoveShows.Landed(Pokerraria.DatabaseV2.GetMove(moveId)?.Type ?? PokemonType.Normal, spot.Middle, spot.Feet.Y, power, last, spot.Feet.X >= other.Feet.X ? 1 : -1);
        GymDepth.Applaud(power, last);
        ScreenWarp.Wave(spot.Middle, (last ? 0.5f : 0f) + power switch
        {
            BattleFx.Power.Weak => 0.2f,
            BattleFx.Power.Normal => 0.4f,
            BattleFx.Power.Strong => 0.9f,
            _ => 1.1f
        });
        if (ClientConfig.Instance.ReducedMotion)
            return;
        var way = new Vector2(MathF.Sign(spot.Feet.X - other.Feet.X), 0.35f);
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(spot.Middle, way,
            power switch { BattleFx.Power.Weak => 2f, BattleFx.Power.Normal => 4f, BattleFx.Power.Strong => 8f, _ => 10f }, 9f,
            power >= BattleFx.Power.Strong ? 22 : 14, -1f, "PokerrariaBattleHit"));
    }

    public static void HPGained(BattleSide side, int gained)
    {
        if (SpotOf(side) is { } spot)
            Fx.Heal(spot, gained);
    }

    public static void PPGained(BattleField field, PokemonData mon, int gained)
    {
        if (gained > 0 && SpotOf(field, mon) is { } spot)
            Fx.Refill(spot, gained);
    }

    public static void StatusChanged(BattleField field, PokemonData mon, NonVolatileStatus status)
    {
        if (StatusVisuals.ColorOf(status) is { } color && SpotOf(field, mon) is { } spot)
            Fx.Mark(spot, color);
    }

    public static void StatsChanged(BattleField field, PokemonData mon, StatStages before, StatStages after)
    {
        // Some may go up while others go down
        if (before.Packed == after.Packed || SpotOf(field, mon) is not { } spot)
            return;
        spot.Flare = 1f;
        BattleMood.StatsChanged(spot == Fx.Own, before, after);
    }

    public static void SentOut(BattleField field, int sideIndex)
    {
        // Players throw a ball, and the Pokémon comes out where it lands
        if (field == BattleClient.LocalClient?.Battle && field?[sideIndex] is { } side && SpotOf(side) is { } spot)
            Fx.Rise(spot, spot.Color, side.Provider is TerramonPlayer ? PokemonPet.BallFlight : 0f);
    }

    public static void Fainted(BattleField field, PokemonData mon)
    {
        if (SpotOf(field, mon) is not { } spot)
            return;
        // A trainer takes theirs back to its ball. A scene does it for the last one of the gym
        if (spot == Fx.Foe && _host is TrainerNPC host && !(BattleMoments.Follows(field) && host.GetBattleTeam().All(other => other == null || other == mon || BattlePlayback.ShownHP(other) == 0)))
        {
            host.CallBack(mon);
            return;
        }

        // And has a word for one of the player's, when there's another to come
        if (spot == Fx.Own && _host is TrainerNPC rival && BattleClient.LocalClient?.Provider?.GetBattleTeam() is { } team && team.Any(other => other != null && other != mon && BattlePlayback.ShownHP(other) > 0))
            Talk.Bark(rival.NPC, "TheirsFell", true, mon.DisplayName);
        Fx.Faint(spot, ColorOf(mon));
        ScreenWarp.Pull(spot.Middle, spot.Radius * 3.4f, 54, 0.8f);
    }

    /// <summary>
    ///     The player's Pokémon went up a level.
    /// </summary>
    public static void LeveledUp()
    {
        if (!_open)
            return;
        Fx.Rise(Fx.Own, BattlePaint.Gold);
        SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.7f });
    }

    public static void Decided(Outcome outcome)
    {
        // Catching has a tune of its own
        if (outcome == Outcome.Won)
            BattleMusic.Celebrate(BattleClient.LocalClient?.Foe ?? _host);
        Fx.Result(Language.GetTextValue($"Mods.Pokerraria.Battle.Result.{outcome}"), outcome != Outcome.Lost);
        if (outcome == Outcome.Caught)
            Fx.Mark(Fx.Foe, BattlePaint.Gold);
        else if (outcome == Outcome.Won)
            SoundEngine.PlaySound(TerramonSoundID.ShinySparkle with { Volume = 0.5f });
    }

    #endregion

    // Under a harsh sun the day stays (or comes back)
    private static bool NightWanted => ClientConfig.Instance.AuroraBattles &&
                                       BattlePlayback.ShownField(BattleClient.LocalClient?.Battle).Weather is not (BattleWeather.SunnyDay or BattleWeather.DesolateLand);

    private static float MoveTowards(float value, float target, float step)
        => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;

        // However it ended, the stage doesn't stay behind
        if (_open && !BattleClient.LocalBattleOngoing)
            _open = false;

        Fx.Calm = ClientConfig.Instance.ReducedMotion;
        if (_open)
        {
            FindSpots();
            if (ZoomFor(0f) is var less && less < _zoomWanted)
                _zoomWanted = less;
            else if (ZoomFor(0.2f) is var more && more > _zoomWanted)
                _zoomWanted = more;
            _zoom = MoveTowards(_zoom, _zoomWanted, 0.012f);
            // A spotlight on both of them, whatever the hour or the depth
            foreach (var spot in (ReadOnlySpan<BattleFx.Spot>)[Fx.Own, Fx.Foe])
            {
                var light = new Vector3(0.78f, 0.84f, 1f) * (0.95f + 0.2f * MathF.Sin(BattleLook.Time * 1.7f)) * (_night > 0f ? 1f : 0.6f);
                Lighting.AddLight(spot.Middle, light);
                Lighting.AddLight(spot.Feet - new Vector2(0f, 6f), light * 0.7f);
            }

            // And a softer one on who sent them out
            Lighting.AddLight(Main.LocalPlayer.Center, 0.62f, 0.66f, 0.8f);
            if (BattleClient.LocalClient?.Foe is TrainerNPC rival)
                Lighting.AddLight(rival.NPC.Center, 0.62f, 0.66f, 0.8f);
        }

        BattleShell.Update();
        var hp = TestBattleUI.PlayerPanel.HPPart;
        Fx.Update(_open, _open && hp is > 0f and <= 0.2f);
        _night = MoveTowards(_night, _open && NightWanted ? 1f : 0f, 1f / DawnTime);
        if (!_open)
            _close = MoveTowards(_close, 0f, 1f / ZoomOutTime);
        if (_night > 0f && !SkyManager.Instance[SkyKey].IsActive())
            SkyManager.Instance.Activate(SkyKey);
    }

    #region Where they stand

    private static void FindSpots()
    {
        var client = BattleClient.LocalClient;
        var own = TestBattleUI.PlayerPanel.DisplayedMon;
        var foe = TestBattleUI.FoePanel.DisplayedMon;
        Place(Fx.Own, client?.Provider, own);
        Place(Fx.Foe, client?.Foe, foe);
    }

    private static void Place(BattleFx.Spot spot, IBattleProvider provider, PokemonData mon)
    {
        spot.On = mon != null && BattlePlayback.ShownHP(mon) > 0;
        if (Feet(provider, out var size) is not { } feet)
        {
            spot.On = false;
            return;
        }

        spot.Feet = Ground(feet);
        spot.Radius = MathHelper.Clamp(size * 0.5f + 16f, 28f, 62f);
    }

    /// <summary>
    ///     Where the feet of a participant's Pokémon are in the world, and about how wide it is.
    /// </summary>
    private static Vector2? Feet(IBattleProvider provider, out float size)
    {
        size = 40f;
        switch (provider)
        {
            case TerramonPlayer player:
                if (player.ActivePetProjectile is not { Projectile.active: true } pet)
                    return null;
                size = Math.Max(pet.Projectile.width, pet.Projectile.height);
                return pet.Feet;
            case TrainerNPC trainer when trainer.NPC.active && trainer.BattlePokemonCenter != null:
                return trainer.BattlePokemonFeet;
            default:
                if (provider?.SyncedEntity is not { active: true } entity)
                    return null;
                size = Math.Max(entity.width, entity.height);
                return entity.Bottom;
        }
    }

    // The feet of both, for the camera. One that just left (caught, or on its way to be replaced) counts where it was
    private static (Vector2? Own, Vector2? Foe) Both()
    {
        var client = BattleClient.LocalClient;
        return (Feet(client?.Provider, out _) ?? Last(Fx.Own), Feet(client?.Foe, out _) ?? Last(Fx.Foe));

        static Vector2? Last(BattleFx.Spot spot) => _open && spot.Feet != Vector2.Zero ? spot.Feet : null;
    }

    // The top of the ground right under some feet: the ones that float get their circle down there
    internal static Vector2 Ground(Vector2 feet)
    {
        if (BattleCourt.Flat)
            return new Vector2(feet.X, BattleCourt.Level + 1f);
        var x = (int)(feet.X / 16f);
        var from = (int)((feet.Y - 8f) / 16f);
        for (var y = from; y < from + 6; y++)
        {
            if (!WorldGen.InWorld(x, y, 2))
                break;
            var tile = Main.tile[x, y];
            if (!tile.HasTile || tile.IsActuated || (!Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]))
                continue;
            var top = y * 16f + (tile.IsHalfBlock ? 8f : 0f);
            return top < feet.Y - 6f ? feet : new Vector2(feet.X, top + 1f);
        }

        return feet;
    }

    /// <summary>
    ///     Where the foe is (its Pokémon, or whoever is about to send one out), in the world.
    /// </summary>
    public static Vector2? FoeMiddle
        => Feet(BattleClient.LocalClient?.Foe, out var size) is { } feet ? feet - new Vector2(0f, size * 0.5f) : null;

    /// <summary>
    ///     Where the battle wants the middle of the screen: between both Pokémon, which stand a little under it so
    ///     there's more sky than ground, leaning towards the one attacking.
    /// </summary>
    public static Vector2? CameraTarget
    {
        get
        {
            var (own, foe) = Both();
            if (own == null && foe == null)
                return null;
            var middle = (own ?? foe.Value) * 0.5f + (foe ?? own.Value) * 0.5f;
            if (!_open)
                return middle - new Vector2(0f, 26f);
            // Never behind the box with its hints, which takes more of a small screen
            var clear = 0.5f - (BattleScreenPaint.MenuHeight + 48f) * BattleLook.Scale / BattleLook.Height;
            return middle + Fx.Lean - new Vector2(0f, BattleLook.Height * MathHelper.Clamp(clear, 0f, BattleGround.InArena ? 0.12f : 0.15f) / _zoom);
        }
    }

    #endregion

    #region Zoom

    /// <summary>
    ///     How close the camera gets: a little closer than the world is seen in, with both Pokémon and what's around them on
    ///     the screen. In steps, to keep the pixels of the world even.
    /// </summary>
    /// <param name="spare">How much closer it must fit (so it doesn't go back and forth right at a step).</param>
    private static float ZoomFor(float spare)
    {
        float width = BattleLook.Width, height = BattleLook.Height;
        // How much of the world fits from the top to the bottom, in its pixels
        var seen = ClientConfig.Instance.BattleCamera switch { BattleCamera.Close => 540f, BattleCamera.Far => 960f, _ => 720f };
        var closest = Math.Max(1f, MathF.Round(height / seen * 2f, MidpointRounding.AwayFromZero) / 2f);
        if (Both() is not ({ } own, { } foe))
            return closest;
        var fits = Math.Min(width * 0.56f / (MathF.Abs(own.X - foe.X) + 110f), height * 0.42f / (MathF.Abs(own.Y - foe.Y) + 90f));
        return MathHelper.Clamp(MathF.Floor((fits - spare) * 2f) / 2f, 1f, closest);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.gameMenu || (_close <= 0f && _rush <= 0f))
            return;
        // The zoom keys work in battle too
        var keys = Main.GameZoomTarget / _zoomTarget;
        var closer = MathHelper.SmoothStep(0f, 1f, _close);
        var zoom = MathHelper.Lerp(transform.Zoom.X, _zoom * keys, closer);
        zoom *= 1f + _rush * 0.1f + MathF.Pow(_rush, 3f) * 0.35f;
        transform.Zoom = new Vector2(zoom * MathHelper.Lerp(1f, Fx.Zoom, closer));
    }

    #endregion

    #region Sky and light

    /// <summary>
    ///     The world under the battle's night: a clear blue one, bright enough to see everything.
    /// </summary>
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (_night <= 0f || Main.gameMenu)
            return;
        tileColor = Color.Lerp(tileColor, new Color(62, 74, 142), _night);
        backgroundColor = Color.Lerp(backgroundColor, new Color(64, 78, 158), _night);
    }

    private static void HideSun(On_Main.orig_DrawSunAndMoon orig, Main self, Main.SceneArea sceneArea, Color moonColor,
        Color sunColor, float tempMushroomInfluence)
    {
        // No sun in a night sky; the moon is welcome
        if (_night < 0.5f || !Main.dayTime || Main.gameMenu)
            orig(self, sceneArea, moonColor, sunColor, tempMushroomInfluence);
    }

    private sealed class Sky : CustomSky
    {
        // Both rows of mountains are done by this depth, and the trees come after it (see SkyRift)
        private const float PastTheMountains = 4.9f;

        private bool _active;

        public override void Update(GameTime gameTime)
        {
            if (_night <= 0f)
                _active = false;
        }

        public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
        {
            var far = maxDepth >= float.MaxValue && minDepth < float.MaxValue;
            var near = maxDepth >= PastTheMountains && minDepth < PastTheMountains;
            // On the night the sky cracks, its own lights are already there
            var strength = _night * (1f - SkyRift.Strength);
            if ((!far && !near) || strength <= 0f || Main.screenPosition.Y > Main.worldSurface * 16.0 + 16.0 ||
                CaptureManager.Instance.IsCapturing || _aurora is not { IsLoaded: true })
                return;

            int width = Main.screenWidth, height = Main.screenHeight;
            var drift = Main.screenPosition.X * 0.004f;
            var time = BattleLook.Time * 1.6f;
            var matrix = Main.CurrentFrameFlags.Hacks.CurrentBackgroundMatrixForCreditsRoll;

            // Sharp pixels, not the smooth ones the background is drawn with
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);
            if (far)
                SkyRiftPainter.DrawAurora(spriteBatch, _aurora.Value, width, height, drift, time, strength * 0.9f);
            if (near)
                SkyRiftPainter.DrawAurora(spriteBatch, _aurora.Value, width, height, drift, time, strength * 0.5f, 0.06f, 0f);
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, matrix);
        }

        public override bool IsActive() => _active;

        public override void Activate(Vector2 position, params object[] args) => _active = true;

        public override void Deactivate(params object[] args) => _active = false;

        public override void Reset() => _active = false;
    }

    #endregion

    #region Drawing in the world

    private static void DrawBehindPokemon(On_Main.orig_DoDraw_DrawNPCsOverTiles orig, Main self)
    {
        if (!Main.gameMenu && (Fx.Any || MoveShows.Fx.Any || BattleMood.Fx.Any || BattleCourt.Flat || BattleShell.Any))
            BattleLook.PaintWorld(Main.spriteBatch, PaintBehind);

        orig(self);
    }

    // From the ground up
    internal static void PaintBehind(SpriteBatch batch)
    {
        BattleCourt.Draw(batch);
        MoveShows.Prepare();
        BattleMood.DrawBehind(batch);
        BattleShell.Draw(batch, true);
        Fx.DrawBehind(batch, BattleLook.Time);
        MoveShows.Fx.DrawBehind(batch, BattleLook.Time);
    }

    /// <summary>
    ///     Draws the lights in front of the Pokémon (called by <see cref="MoveVisuals" />, right after the moves).
    /// </summary>
    public static void DrawFront()
    {
        if (Main.gameMenu || (!Fx.Any && !MoveShows.Fx.Any && !BattleMood.Fx.Any && !BattleShell.Any))
            return;
        BattleLook.PaintWorld(Main.spriteBatch, batch =>
        {
            MoveShows.Prepare();
            BattleShell.Draw(batch, false);
            BattleMood.DrawFront(batch);
            MoveShows.Fx.DrawFront(batch, BattleLook.Time);
            Fx.DrawFront(batch, BattleLook.Time);
        });
    }

    #endregion
}
