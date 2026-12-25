using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.Projectiles;
using Pokerraria.Core;
using Pokerraria.Core.Abstractions;

namespace Pokerraria.Content.Effects;

// What Pokémon let out just by being there, what the player's feet kick up, and who swims in deep water
public sealed partial class LivingWorld
{
    /// <summary>
    ///     Someone swimming by in deep water, seen through it.
    /// </summary>
    private sealed class Swimmer
    {
        public string Who;
        public Vector2 At;
        public float Speed, Age, Length, Shown, Facing; // Facing goes from one side to the other as it turns
        public int Way, Seed;
    }

    private static readonly List<Swimmer> Swimmers = [];
    private static float _fall; // How fast the player was falling

    // Each Pokémon lets out a little of its own type now and then: an ember, a drop, a leaf...
    private static void BreathOfPokemon(float amount)
    {
        var view = View;
        view.Inflate(30, 30);
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is PokemonNPC wild && !npc.hide && npc.Opacity > 0.9f)
                Breath(wild, npc, view, amount * 0.6f);
        }

        foreach (var projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is PokemonPet pet && !projectile.hide && projectile.Opacity > 0.9f)
                Breath(pet, projectile, view, amount);
        }
    }

    private static void Breath(IPokemonEntity pokemon, Entity body, Rectangle view, float amount)
    {
        if (!Chance(amount * (body.velocity.LengthSquared() > 1f ? 0.04f : 0.022f)) || !view.Intersects(body.Hitbox) || pokemon.Schema?.Types is not { Count: > 0 } types)
            return;
        var type = types[types.Count > 1 && Chance(0.35f) ? 1 : 0];
        Elements.Breath(Air, ParticipantPanel.EmblemOf(type), body.Center, body.Size * 0.5f, body.Bottom.Y);
    }

    // Running and landing kick up what's on the ground
    private static void Steps(Player player)
    {
        var fell = _fall;
        _fall = player.velocity.Y * player.gravDir;
        if (player.velocity.Y != 0f || player.gravDir < 0f || player.dead || player.wet)
            return;
        var landed = fell > 7f;
        if (!landed && (Math.Abs(player.velocity.X) < 3.4f || Main.GameUpdateCount % 9 != 0))
            return;
        var column = (int)(player.Center.X / 16f);
        var row = (int)((player.Bottom.Y + 4f) / 16f);
        if (!WorldGen.InWorld(column, row, 2) || !Main.tile[column, row].HasUnactuatedTile)
            return;

        var tile = Main.tile[column, row].TileType;
        var grass = TileID.Sets.Grass[tile] || TileID.Sets.Leaves[tile];
        var snow = TileID.Sets.Snow[tile];
        var sand = Main.tileSand[tile];
        var many = landed ? (int)Math.Min(12f, fell) : 1;
        for (var i = 0; i < many; i++)
        {
            var side = landed ? (i % 2 == 0 ? 1f : -1f) * Roll(0.8f, 2.8f) : -player.direction * Roll(0.4f, 1.4f);
            var at = new Vector2(player.Center.X + Math.Sign(side) * Roll(2f, 12f), player.Bottom.Y - Roll(1f, 5f));
            if (grass && Chance(0.6f))
                Air.Add(new Mote { Look = Look.Leaf, At = at, Move = new Vector2(side, Roll(-2f, -0.8f)), Drag = 0.95f, Fall = 0.05f, Sway = 0.5f, Spin = 0.14f, Floor = player.Bottom.Y, Length = Roll(40f, 70f), Color = tile == TileID.HallowedGrass ? new Color(110, 200, 240) : Between(new Color(66, 160, 70), new Color(150, 200, 90)), Seed = Any });
            else if (snow && Chance(0.5f))
                Air.Add(new Mote { Look = Look.Flake, At = at, Move = new Vector2(side, Roll(-1.8f, -0.6f)), Drag = 0.95f, Fall = 0.05f, Floor = player.Bottom.Y, Length = Roll(30f, 54f), Color = new Color(232, 246, 255), Seed = Any });
            else if (landed || sand || snow)
                Air.Add(new Mote { Look = Look.Puff, At = at, Move = new Vector2(side, Roll(-0.5f, -0.1f)), Drag = 0.92f, Length = Roll(20f, 34f), Color = (sand ? new Color(226, 196, 132) : snow ? new Color(226, 240, 252) : new Color(186, 178, 170)) * 0.6f, Seed = Any });
        }
    }

    // Water there, and over and under it too
    private static bool Deep(Vector2 at)
    {
        int x = (int)(at.X / 16f), y = (int)(at.Y / 16f);
        if (!WorldGen.InWorld(x, y, 3))
            return false;
        for (var row = y - 1; row <= y + 1; row++)
        {
            if (Main.tile[x, row].LiquidAmount < 200 || Main.tile[x, row].LiquidType != LiquidID.Water || Solid(new Vector2(at.X, row * 16f)))
                return false;
        }

        return true;
    }

    private static void UpdateSwimmers(Player player, float amount)
    {
        for (var i = Swimmers.Count - 1; i >= 0; i--)
        {
            var fish = Swimmers[i];
            var near = player.DistanceSQ(fish.At);
            // It keeps away from the player, and turns before the shore
            var scared = near < 130f * 130f;
            if (scared)
                fish.Way = fish.At.X > player.Center.X ? 1 : -1;
            if (!Deep(fish.At + new Vector2(fish.Way * 28f, 0f)))
            {
                if (Deep(fish.At - new Vector2(fish.Way * 28f, 0f)))
                    fish.Way = -fish.Way;
                else
                    fish.Age = Math.Max(fish.Age, fish.Length - 20f);
            }

            fish.Facing += MathHelper.Clamp(fish.Way - fish.Facing, -0.14f, 0.14f);
            var next = fish.At + new Vector2(fish.Facing * fish.Speed * (scared ? 2.6f : 1f), MathF.Sin(fish.Age * 0.035f + fish.Seed) * 0.25f);
            if (Deep(next))
                fish.At = next;
            fish.Shown += MathHelper.Clamp((fish.Length - fish.Age > 40f && Deep(fish.At) ? 1f : 0f) - fish.Shown, -0.03f, 0.03f);
            if (Main.rand.NextBool(150))
                Air.Add(new Mote { Look = Look.Bubble, At = fish.At + new Vector2(fish.Way * 12f, -4f), Move = new Vector2(0f, -0.7f), Sway = 0.3f, Length = 40f, Color = new Color(190, 232, 255) * 0.7f, Seed = Any });
            if (++fish.Age >= fish.Length || near > 2600f * 2600f)
                Swimmers.RemoveAt(i);
        }

        if (Main.GameUpdateCount % 90 != 0 || Swimmers.Count > 8 || !Chance(amount))
            return;
        var view = View;
        var column = (int)(Roll(view.Left - 160f, view.Right + 160f) / 16f);
        if (!FindWater(column, view.Top / 16 - 6, view.Bottom / 16, false, out var top, out var depth) || depth < 5)
            return;
        var place = new Vector2(column * 16f + 8f, (top + Roll(2f, depth - 1.5f)) * 16f);
        var (who, count) = Main.rand.Next(12) switch
        {
            0 or 1 or 2 => ("Magikarp", Main.rand.Next(2, 6)),
            3 or 4 => ("Goldeen", Main.rand.Next(2, 5)),
            5 => ("Seaking", Main.rand.Next(1, 3)),
            6 or 7 => player.ZoneBeach ? ("Tentacool", Main.rand.Next(2, 5)) : ("Poliwag", Main.rand.Next(2, 5)),
            8 or 9 => ("Horsea", Main.rand.Next(2, 5)),
            10 => player.ZoneBeach ? ("Tentacruel", 1) : ("Seadra", 1),
            // Few have ever seen one
            _ => Chance(0.25f) ? ("Dragonair", 1) : ("Seadra", 1)
        };
        PokemonAnimations.Get(who); // Starts loading, to be ready when it's seen
        var way = Main.rand.NextBool() ? 1 : -1;
        for (var i = 0; i < count; i++)
        {
            var at = place + new Vector2(-way * i * Roll(24f, 40f), Roll(-26f, 26f));
            if (Deep(at))
                Swimmers.Add(new Swimmer { Who = who, At = at, Way = way, Facing = way, Speed = Roll(0.5f, 0.95f), Length = Roll(900f, 1800f), Seed = Main.rand.Next(100) });
        }
    }

    private static void DrawSwimmers(SpriteBatch batch)
    {
        foreach (var fish in Swimmers)
        {
            if (fish.Shown <= 0f || !Frame(fish.Who, fish.Seed * 7, out var texture, out var source, out var scale))
                continue;
            // The water takes most of its color
            var light = LightAt(fish.At);
            var color = BattlePaint.Mix(new Color(40, 78, 140), Color.White, 0.42f);
            color = new Color(color.R * light.R / 255, color.G * light.G / 255, color.B * light.B / 255) * (0.72f * fish.Shown);
            batch.Draw(texture, new Vector2(MathF.Round(fish.At.X), MathF.Round(fish.At.Y)), source, color, 0f, source.Size() / 2f, new Vector2(Math.Max(0.12f, Math.Abs(fish.Facing)), 1f) * scale,
                fish.Facing > 0f ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    ///     The frame of a Pokémon's walk to draw right now.
    /// </summary>
    /// <param name="ahead">Ticks ahead of the others, so a group doesn't move as one.</param>
    /// <param name="scale">How big it is in the world.</param>
    private static bool Frame(string who, int ahead, out Texture2D texture, out Rectangle source, out float scale)
    {
        (texture, source, scale) = (null, default, 1f);
        if (PokemonAnimations.Get(who) is not { } set || !set.Anims.TryGetValue(PokemonAnimState.Walk, out var anim) || anim.Texture is not { IsLoaded: true })
            return false;
        var tick = ((int)(Main.GlobalTimeWrappedHourly * 60f) + ahead) % anim.Total;
        var frame = 0;
        while (frame < anim.Durations.Length - 1 && tick >= anim.Durations[frame])
            tick -= anim.Durations[frame++];
        (texture, source, scale) = (anim.Texture.Value, new Rectangle(frame * anim.FrameWidth, 0, anim.FrameWidth, anim.FrameHeight), set.WorldScale);
        return true;
    }
}
