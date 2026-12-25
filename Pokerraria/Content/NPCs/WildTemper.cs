using Pokerraria.Content.Effects;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.GameContent.UI;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs;

// How a wild Pokémon takes a ball that failed to hold it, thrown outside of a battle: it may run away for good, or go
// straight for whoever threw it
public partial class PokemonNPC
{
    private enum Temper : byte { Calm, Flees, Angry }

    // Ticks to disappear, to show it's angry, and to get to whoever threw the ball
    private const int RunTicks = 54, RageTicks = 34, ChargeTicks = 90;

    private Temper _temper;
    private byte _thrower;
    private int _temperTime;
    private int _runsTo;

    /// <summary>
    ///     A ball thrown outside of a battle just failed to hold this Pokémon. Fast ones tend to flee, and strong ones to
    ///     fight; a shiny one never leaves. Runs on the server or in singleplayer.
    /// </summary>
    /// <param name="thrower">The player who threw it.</param>
    public void AfterFailedCatch(int thrower)
    {
        var stats = Schema.BaseStats;
        var flees = Data.IsShiny ? 0f : MathHelper.Clamp(0.06f + stats.Speed / 480f, 0.12f, 0.32f);
        var fights = MathHelper.Clamp(0.08f + Math.Max(stats.Attack, stats.SpAtk) / 400f, 0.2f, 0.42f);
        var roll = Main.rand.NextFloat();
        SetTemper(roll < flees ? Temper.Flees : roll < flees + fights && CanFight(Main.player[thrower]) ? Temper.Angry : Temper.Calm, thrower);
    }

    private void SetTemper(Temper temper, int thrower)
    {
        if (temper == Temper.Calm)
            return;
        (_temper, _thrower, _temperTime) = (temper, (byte)thrower, 0);
        NPC.netUpdate = true;
        var key = "Mods.Pokerraria.Battle." + (temper == Temper.Flees ? "BrokeFreeAndFled" : "BrokeFreeAngry");
        var color = temper == Temper.Flees ? new Color(255, 190, 110) : new Color(255, 120, 100);
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key, Data.DisplayName), color, thrower);
        else
            Main.NewText(Language.GetTextValue(key, Data.DisplayName), color);
    }

    // The server only knows part of it: in the end it's up to whoever threw it
    private static bool CanFight(Player player)
        => player is { active: true, dead: false } && (Main.netMode == NetmodeID.Server || player.Pokerraria() is { HasChosenStarter: true } trainer &&
            trainer.GetActivePokemon() is { HP: > 0 } && trainer.BattleClient is not { Foe: not null });

    // After everything else decided where it goes
    public override void PostAI()
    {
        if (_temper == Temper.Calm)
            return;
        if (PlasmaState || Data is not { HP: > 0 } || BattleClient?.Foe != null)
        {
            Calm();
            return;
        }

        _temperTime++;
        if (_temper == Temper.Flees)
            RunAway();
        else
            Charge();
    }

    private void Calm()
    {
        _temper = Temper.Calm;
        NPC.alpha = 0;
    }

    private void RunAway()
    {
        if (_temperTime == 1)
        {
            _runsTo = Main.player[_thrower].Center.X < NPC.Center.X ? 1 : -1;
            if (!Main.dedServ)
                SoundEngine.PlaySound(Data.GetCry() with { Pitch = 0.3f }, NPC.position);
            if (!NPC.noGravity)
                NPC.velocity.Y = -4.5f;
        }

        var t = _temperTime / (float)RunTicks;
        NPC.velocity.X = _runsTo * MathHelper.Lerp(1.5f, 7f, Math.Min(1f, t * 1.8f));
        if (NPC.noGravity)
            NPC.velocity.Y = -0.6f - 3.4f * t;
        else if (NPC.collideX && NPC.velocity.Y == 0f)
            NPC.velocity.Y = -6f;
        NPC.spriteDirection = NPC.direction = _runsTo;
        NPC.alpha = (int)(255f * MathHelper.Clamp((t - 0.5f) * 2f, 0f, 1f));
        if (!Main.dedServ && _temperTime % 4 == 0 && (NPC.velocity.Y == 0f || NPC.noGravity))
            Dust.NewDustDirect(NPC.BottomLeft - new Vector2(0f, 6f), NPC.width, 6, DustID.Smoke, -_runsTo * 1.5f, -0.6f, 110, default, 1.2f).noGravity = true;
        if (_temperTime < RunTicks || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.active = false;
        if (Main.dedServ)
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    private void Charge()
    {
        var target = Main.player[_thrower];
        var way = target.Center.X > NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = NPC.direction = way;
        if (_temperTime == 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                EmoteBubble.NewBubble(EmoteID.EmotionAnger, new WorldUIAnchor(NPC), RageTicks + 50);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(Data.GetCry() with { Pitch = -0.25f }, NPC.position);
                ScreenWarp.Wave(NPC.Center, 0.35f);
            }
        }

        if (_temperTime <= RageTicks)
        {
            // Trembling with rage
            NPC.velocity.X = 0f;
            NPC.gfxOffY = _temperTime % 4 < 2 ? 0f : -2f;
            return;
        }

        var after = _temperTime - RageTicks;
        var near = Math.Abs(target.Center.X - NPC.Center.X) < 84f + NPC.width / 2f;
        NPC.velocity.X = near ? NPC.velocity.X * 0.7f : way * Math.Min(6.5f, 1.5f + after * 0.4f);
        if (NPC.noGravity)
            NPC.velocity.Y = MathHelper.Clamp((target.Center.Y - NPC.Center.Y) * 0.06f, -4f, 4f);
        else if (NPC.collideX && NPC.velocity.Y == 0f)
            NPC.velocity.Y = -6.5f;
        if (!Main.dedServ && after % 3 == 0 && !near)
            Dust.NewDustDirect(NPC.BottomLeft - new Vector2(0f, 6f), NPC.width, 6, DustID.Smoke, -way * 2f, -0.8f, 90, default, 1.3f).noGravity = true;

        // It's the player's own game that starts their battles. The others wait for it, or for it to give up
        if (Main.myPlayer == _thrower && !Main.dedServ && (near && after > 12 || after >= ChargeTicks))
        {
            var reach = NPC.DistanceSQ(target.Center) < 700f * 700f;
            Calm();
            if (reach && CanFight(target))
                TerramonPlayer.LocalPlayer.StartBattle(this);
        }
        else if (after > ChargeTicks + 60)
            Calm();
    }

    /// <summary>
    ///     Puts its feet where a ball opened, out of the blocks around: a tall one with its middle there would be half
    ///     buried, and fall through the ground.
    /// </summary>
    /// <param name="ball">The middle of the ball.</param>
    public void ComeOut(Vector2 ball)
    {
        NPC.Bottom = ball + new Vector2(0f, 7f);
        var at = NPC.position;
        for (var up = 0; up <= 96; up += 4)
        {
            for (var aside = 0; aside <= 48; aside += 8)
            {
                foreach (var x in (ReadOnlySpan<int>)[aside, -aside])
                {
                    var there = at + new Vector2(x, -up);
                    if (Collision.SolidCollision(there, NPC.width, NPC.height))
                        continue;
                    NPC.position = there;
                    return;
                }
            }
        }
    }
}
