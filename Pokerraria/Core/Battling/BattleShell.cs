using System.Globalization;
using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Effects;
using Pokerraria.Content.NPCs.Trainers;
using ReLogic.Content;
using Terraria.Audio;

namespace Pokerraria.Core.Battling;

/// <summary>
///     How a trainer's Pokémon that is made for a longer fight takes the blows. Every blow takes a part of its HP between two
///     limits, whatever it was, so nobody brings it down in one and nobody spends the day on it. It can hit harder too:
///     someone who only lasts is no fight either.
/// </summary>
/// <param name="HP">How many times the HP of others of its level it has.</param>
/// <param name="Least">The part of its HP a blow takes, at least...</param>
/// <param name="Most">...and at most.</param>
/// <param name="LeastWeak">The same for one it's weak to.</param>
/// <param name="MostWeak">The same for one it's weak to.</param>
/// <param name="Critical">How much more a critical hit can take.</param>
/// <param name="Bare">How much more everything takes once there's little left of it.</param>
/// <param name="Plates">Whether plates of rock go around it, that also hold for the scenes of the battle.</param>
/// <param name="Size">How many times the size of others like it it's drawn.</param>
/// <param name="Force">How hard its own blows land, or null if it's no different from others there.</param>
public sealed record Stoutness(float HP, float Least, float Most, float LeastWeak, float MostWeak, float Critical, float Bare = 1f, bool Plates = false, float Size = 1f, Force Force = null)
{
    /// <summary>
    ///     The best one of a Gym Leader, in its armor of rock (see <see cref="BattleShell" />).
    /// </summary>
    public static readonly Stoutness Guardian = new(2f, 0.1f, 0.15f, 0.16f, 0.22f, 1.4f, 1.4f, true);

    /// <summary>
    ///     Those of whoever is in a Gym before its Leader: three or four blows each, and a little bigger than the wild ones.
    /// </summary>
    public static readonly Stoutness Trained = new(1.7f, 0.24f, 0.4f, 0.34f, 0.48f, 1.25f, Size: 1.3f, Force: new Force(1.1f, 5, 0.5f, 0.62f));
}

/// <summary>
///     How hard the blows of a trainer's Pokémon land. Whoever comes with a few levels more than it still feels them, and
///     whoever comes with less isn't brought down in one.
/// </summary>
/// <param name="Times">How many times the damage they'd do.</param>
/// <param name="Reach">It hits as if it were at the level of whoever is in front of it, up to this many above its own.</param>
/// <param name="Most">The part of someone's HP that a blow takes, at most.</param>
/// <param name="MostWeak">The same for someone who is weak to it.</param>
public sealed record Force(float Times, int Reach, float Most, float MostWeak);

/// <summary>
///     What makes some Pokémon of a trainer last (see <see cref="Stoutness" />), and the plates of rock around the best one of
///     a Gym Leader: every blow breaks some of them. In the fight against Brock the plates also hold until the scene that
///     comes next is over (see <see cref="BattleMoments" />).
/// </summary>
internal static class BattleShell
{
    // How much more a move that hits many times can take
    private const float Many = 1.3f;

    // The same for a critical hit of one that hits harder, and how much of what a blow can take fits in one hit of many
    private const float CriticalForce = 1.25f, OneOfMany = 0.35f;

    // It has plates down to each of these parts of its HP, and each plate is worth this much
    private const float First = 0.6f, Last = 0.3f, Plate = 0.1f;

    /// <summary>
    ///     What sets it up in Showdown's battle.
    /// </summary>
    /// <param name="side">The side (1 or 2) it's on.</param>
    /// <param name="slot">Its place in the team, from 0.</param>
    internal static string Command(int side, int slot, int hp, Stoutness stout)
        => $">eval (() => {{ const mon = battle.sides[{side - 1}].pokemon[{slot}], hurt = mon.damage.bind(mon), shell = mon.shell = {{ part: 0, held: 0, blow: '', taken: 0 }}; " +
           $"mon.baseMaxhp = mon.maxhp = mon.hp = {hp}; " +
           "mon.damage = (damage, source, effect) => { " +
           "const free = battle.testing && battle.testing.blow && source && source.side !== mon.side; " +
           "if (damage > 0 && !free && source && source !== mon && effect && effect.effectType === 'Move') { " +
           "const hit = mon.getMoveHitData(effect), weak = hit.typeMod > 0, blow = battle.turn + effect.id; " +
           "if (shell.blow !== blow) { shell.blow = blow; shell.taken = 0; } " +
           $"const all = mon.maxhp * (mon.hp <= Math.ceil(mon.maxhp * {Number(Last)}) ? {Number(stout.Bare)} : 1); " +
           $"const least = Math.round(all * (weak ? {Number(stout.LeastWeak)} : {Number(stout.Least)})); " +
           $"const most = Math.round(all * (weak ? {Number(stout.MostWeak)} : {Number(stout.Most)}) * (hit.crit ? {Number(stout.Critical)} : 1) * (effect.multihit ? {Number(Many)} : 1)); " +
           "if (!shell.taken) damage = Math.max(damage, least); " +
           // One that hits many times shares it among them
           "if (effect.multihit) damage = Math.min(damage, Math.ceil(most * 0.4)); " +
           "damage = Math.max(0, Math.min(damage, most - shell.taken)); shell.taken += damage; } " +
           // No blow takes it past a part of its HP while there's a scene to come. That only holds for the turn when one gets
           // there: if whatever had to come then didn't, the next one goes through, so nobody is ever stuck here
           "const left = mon.hp - Math.ceil(mon.maxhp * shell.part); " +
           "if (shell.part > 0 && damage > left) { if (left <= 0 && shell.held !== battle.turn) shell.part = 0; else { shell.held = battle.turn; damage = left; } } " +
           "return damage > 0 ? hurt(damage, source, effect) : 0; }; " +
           (stout.Force is { } force ? Strengthen(force) : string.Empty) + "})()";

    // Its own blows. The damage is changed where Showdown works it out, before anything that has a say in it: a Focus Sash, an
    // Endure and a Substitute go on as always
    private static string Strengthen(Force force)
        => $"mon.force = {{ times: {Number(force.Times)}, reach: {force.Reach}, most: {Number(force.Most)}, weak: {Number(force.MostWeak)}, blow: '', taken: 0 }}; " +
           "if (!battle.actions.forced) { battle.actions.forced = true; const work = battle.actions.getDamage.bind(battle.actions); " +
           "battle.actions.getDamage = (source, target, move, quiet) => { const force = source && source !== target && source.force; if (!force) return work(source, target, move, quiet); " +
           "const own = source.level, level = Math.max(own, Math.min(target.level, own + force.reach)), stats = source.storedStats, atk = stats.atk, spa = stats.spa; " +
           "const grown = stat => Math.floor((stat - 5) * level / own + 5); let damage; " +
           "try { source.level = level; stats.atk = grown(atk); stats.spa = grown(spa); damage = work(source, target, move, quiet); } finally { source.level = own; stats.atk = atk; stats.spa = spa; } " +
           "if (typeof damage !== 'number' || damage <= 0 || !move.id) return damage; " +
           "const hit = target.getMoveHitData(move), blow = battle.turn + move.id; if (force.blow !== blow) { force.blow = blow; force.taken = 0; } " +
           $"const most = Math.max(1, Math.round(target.maxhp * (hit.typeMod > 0 ? force.weak : force.most) * (hit.crit ? {Number(CriticalForce)} : 1))); " +
           $"damage = Math.max(1, Math.min(Math.round(damage * force.times), move.multihit ? Math.ceil(most * {Number(OneOfMany)}) : most, most - force.taken)); " +
           "force.taken += damage; return damage; }; } ";

    internal static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    #region How it looks

    private struct Rock
    {
        public bool On;
        public float Out; // How far on its way up from the ground, 0 to 1
        public float Shake;
    }

    private const int Cell = 28, Px = 2, Most4 = 4;

    private static readonly Rock[] Rocks = new Rock[Most4];
    private static Asset<Texture2D> _sheet;
    private static PokemonData _whose;
    private static float _turn;
    private static int _wait;
    private static float _worn; // How much of the plate that goes next is gone
    private static Vector2 _feet;
    private static float _wide, _tall;

    /// <summary>
    ///     Whether there's anything of it to draw.
    /// </summary>
    internal static bool Any => _whose != null;

    /// <summary>
    ///     The parts of the HP of this Pokémon where its plates hold, or null if it has none.
    /// </summary>
    internal static float[] MarksOf(PokemonData mon) => mon is { Stout.Plates: true } ? Marks : null;

    private static readonly float[] Marks = [Last, First];

    // How many it should have now, and how much of the next one to go is left
    private static int Wanted(PokemonData mon, out float worn)
    {
        worn = 0f;
        var part = BattlePlayback.ShownHP(mon) / (float)Math.Max((ushort)1, BattlePlayback.ShownMaxHP(mon));
        var floor = BattleMoments.HoldsAt(BattleClient.LocalClient?.Battle) ?? (part > First ? First : part > Last ? Last : 1f);
        var plates = (part - floor) / Plate - 0.02f;
        if (plates <= 0f)
            return 0;
        worn = MathF.Ceiling(plates) - plates;
        return Math.Min(Most4, (int)MathF.Ceiling(plates));
    }

    internal static void Clear()
    {
        _whose = null;
        Array.Clear(Rocks);
    }

    /// <summary>
    ///     One tick of the local player's battle.
    /// </summary>
    internal static void Update()
    {
        var foe = BattleClient.LocalClient?.Foe as TrainerNPC;
        var mon = foe?.BattlePokemon;
        if (mon is not { Stout.Plates: true } || !BattleStage.Open || BattleMood.BodyOf(foe) is not { } body)
        {
            Clear();
            return;
        }

        if (_whose != mon)
        {
            Clear();
            _whose = mon;
            _wait = 50; // It has to be out of its ball first
        }

        _feet = body.Feet + BattleLunge.OffsetOf(foe);
        (_wide, _tall) = (PokemonAnimations.ReachOf(mon) + 50f, body.Tall);
        _turn += 0.021f;
        var wanted = foe.BattlePokemonCenter == null ? 0 : Wanted(mon, out _worn);
        var many = 0;
        for (var i = 0; i < Rocks.Length; i++)
        {
            ref var rock = ref Rocks[i];
            if (rock.On)
                many++;
            rock.Out = rock.On ? Math.Min(1f, rock.Out + 1f / 26f) : 0f;
            rock.Shake *= 0.88f;
        }

        if (_wait > 0)
        {
            _wait--;
            return;
        }

        if (many > wanted)
        {
            for (var i = Rocks.Length - 1; i >= 0; i--)
            {
                if (!Rocks[i].On)
                    continue;
                Break(i);
                break;
            }

            _wait = many - 1 > wanted ? 5 : 0;
        }
        else if (many < wanted)
        {
            for (var i = 0; i < Rocks.Length; i++)
            {
                if (Rocks[i].On)
                    continue;
                Rocks[i] = new Rock { On = true };
                Rise(i);
                break;
            }

            _wait = 9;
        }
    }

    // Where one of them is, and how far to the front (1) or the back (-1)
    private static Vector2 Place(int i, out float front)
    {
        var angle = _turn + i * MathHelper.TwoPi / Rocks.Length;
        front = MathF.Sin(angle);
        var around = _feet + new Vector2(MathF.Cos(angle) * _wide, -_tall * 0.5f + front * 20f + MathF.Sin(_turn * 2.3f + i * 1.7f) * 5f);
        var t = Rocks[i].Out;
        if (t >= 1f)
            return around;
        // It comes out of the ground
        var u = 1f - (1f - t) * (1f - t) * (1f - t);
        var from = _feet + new Vector2(MathF.Cos(angle) * _wide * 1.2f, 14f);
        return Vector2.Lerp(from, around, u) - new Vector2(0f, 26f * MathF.Sin(u * MathF.PI));
    }

    private static void Break(int i)
    {
        var at = Place(i, out _);
        Rocks[i] = default;
        for (var k = 0; k < 13; k++)
        {
            var (sin, cos) = MathF.SinCos(Main.rand.NextFloat(MathHelper.TwoPi));
            var far = Main.rand.NextFloat(1.2f, 5.2f);
            MoveShows.Fx.Motes.Add(new Mote
            {
                Look = Look.Rock, At = at + new Vector2(cos, sin) * 7f, Move = new Vector2(cos * far, sin * far - 1.6f), Drag = 0.97f, Fall = 0.2f, Spin = 0.25f, Floor = _feet.Y + Main.rand.NextFloat(-3f, 7f),
                Length = Main.rand.NextFloat(38f, 64f), Size = 2f, Color = Color.Lerp(new Color(146, 127, 117), new Color(222, 205, 176), Main.rand.NextFloat())
            });
        }

        for (var k = 0; k < 9; k++)
        {
            var (sin, cos) = MathF.SinCos(Main.rand.NextFloat(MathHelper.TwoPi));
            MoveShows.Fx.Motes.Add(new Mote
            {
                Look = k % 3 == 0 ? Look.Star : Look.Dot, At = at, Move = new Vector2(cos, sin) * Main.rand.NextFloat(2f, 6f), Drag = 0.88f, Length = Main.rand.NextFloat(14f, 26f), Size = 2f,
                Color = new Color(255, 190, 96), Light = true
            });
        }

        SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = 0.25f, MaxInstances = 3 }, at);
        SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.8f, Pitch = -0.35f, MaxInstances = 3 }, at);
        // The others feel it
        for (var k = 0; k < Rocks.Length; k++)
            Rocks[k].Shake = 1f;
    }

    private static void Rise(int i)
    {
        var from = new Vector2(Place(i, out _).X, _feet.Y);
        for (var k = 0; k < 6; k++)
        {
            MoveShows.Fx.Motes.Add(new Mote
            {
                Look = k < 3 ? Look.Puff : Look.Rock, At = from + new Vector2(Main.rand.NextFloat(-12f, 12f), 0f), Move = new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-2.6f, -0.4f)), Drag = 0.95f,
                Fall = k < 3 ? 0f : 0.18f, Floor = k < 3 ? 0f : _feet.Y + 4f, Length = Main.rand.NextFloat(20f, 36f), Size = 2f, Color = new Color(184, 164, 145)
            });
        }

        SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.6f, Pitch = -0.7f, MaxInstances = 4 }, from);
    }

    /// <param name="behind">Whether to draw those behind the Pokémon, or those in front of it.</param>
    internal static void Draw(SpriteBatch batch, bool behind)
    {
        if (_whose == null)
            return;
        _sheet ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Effects/Shell", AssetRequestMode.ImmediateLoad);
        var next = Array.FindLastIndex(Rocks, rock => rock.On);
        for (var i = 0; i < Rocks.Length; i++)
        {
            if (!Rocks[i].On)
                continue;
            var at = Place(i, out var front);
            if (front < 0f != behind)
                continue;
            var shake = Rocks[i].Shake;
            if (shake > 0.05f)
                at += new Vector2(MathF.Sin(Main.GameUpdateCount * 1.9f + i), MathF.Cos(Main.GameUpdateCount * 2.3f + i)) * 5f * shake;
            // The one that goes next shows it once half of it is gone
            var cracked = i == next && _worn > 0.45f;
            var light = Color.Lerp(new Color(132, 124, 142), Color.White, 0.5f + 0.5f * front);
            var tilt = MathF.Sin(_turn * 1.6f + i * 2.1f) * 0.16f + (1f - Rocks[i].Out) * 4f;
            batch.Draw(_sheet.Value, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), new Rectangle(i * Cell, cracked ? Cell : 0, Cell, Cell), light, tilt, new Vector2(Cell / 2f), Px, SpriteEffects.None, 0f);
        }
    }

    internal static void Forget() => _sheet = null;

    #endregion
}
