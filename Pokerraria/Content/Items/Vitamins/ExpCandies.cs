using Pokerraria.Content.Configs;
using Pokerraria.Core.Systems.PokemonDirectUseSystem;
using Pokerraria.Helpers;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.Items;

public abstract class ExpCandy : Vitamin, IPokemonDirectUse
{
    protected override int UseRarity { get; } = ModContent.RarityType<ExpCandyRarity>();

    /// <summary>
    ///     The amount of experience points granted by this Exp. Candy. Around half a level for a Pokémon of the time it's
    ///     found in.
    /// </summary>
    protected abstract int Points { get; }

    public override LocalizedText Tooltip => base.Tooltip.WithFormatArgs(Points);

    public bool AffectedByPokemonDirectUse(PokemonData data)
    {
        return data.Level < Pokerraria.MaxPokemonLevel;
    }

    public int PokemonDirectUse(Player player, PokemonData data, int amount = 1)
    {
        if (player.whoAmI != Main.myPlayer)
        {
            for (var j = 0; j < 40; j++)
            {
                var speed = Main.rand.NextVector2CircularEdge(1f, 1f);
                var d = Dust.NewDustPerfect(player.Center + speed * 26, DustID.FrostHydra);
                d.noGravity = true;
            }

            SoundEngine.PlaySound(in SoundID.Item4, player.position);
            return 0;
        }

        // Get whether fast evolution is enabled
        var clientConfig = ClientConfig.Instance;
        var fastEvolution = clientConfig.FastEvolution;

        // Gain the experience points
        var oldLevel = data.Level;
        var totalExpToGain = Points * amount;
        data.GainExperience(totalExpToGain, out var levelsGained, out var overflow);
        data.PendingEvolutionCheck = false; // Evolution is handled right here; new moves are learned by the player
        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.ExpCandyUse", totalExpToGain - overflow));
        while (overflow > 0) // Use overflow to calculate actual amount of candies used
        {
            amount--;
            overflow -= Points;
        }

        // Visual feedback effects
        SoundEngine.PlaySound(in SoundID.Item4);
        for (var j = 0; j < 40; j++)
        {
            var speed = Main.rand.NextVector2CircularEdge(1f, 1f);
            var d = Dust.NewDustPerfect(player.Center + speed * 26, DustID.FrostHydra);
            d.noGravity = true;
        }

        if (levelsGained > 0)
        {
            Main.NewText(
                Language.GetTextValue("Mods.Pokerraria.Misc.RareCandyUse", data.DisplayName, data.Level));
            CombatText.NewText(player.getRect(), Color.White,
                $"{Language.GetTextValue("Mods.Pokerraria.Battle.LevelLabel")} {oldLevel} > {data.Level}");
            SoundEngine.PlaySound(in SoundID.Item20);
            var queuedEvolution = data.GetQueuedEvolution(EvolutionTrigger.LevelUp);
            if (queuedEvolution != 0)
            {
                if (!fastEvolution)
                {
                    Main.NewText(
                        Language.GetTextValue("Mods.Pokerraria.Misc.PokemonEvolutionReady", data.DisplayName),
                        new Color(50, 255, 130));
                    return amount;
                }
                // The evolution sequence says what it evolved into (and plays the fanfare) at the reveal
                var modPlayer = player.Pokerraria();
                var showPokedexRegistrationMessages = clientConfig.ShowPokedexRegistrationMessages;
                while (queuedEvolution != 0)
                {
                    var evolvedSpeciesName = Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(queuedEvolution);
                    data.EvolveInto(queuedEvolution);
                    var justRegistered =
                        modPlayer.UpdatePokedex(queuedEvolution, PokedexEntryStatus.Registered, shiny: data.IsShiny);
                    if (justRegistered && showPokedexRegistrationMessages)
                    {
                        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.PokedexRegistered", evolvedSpeciesName),
                            new Color(159, 162, 173));
                    }
                    queuedEvolution = data.GetQueuedEvolution(EvolutionTrigger.LevelUp);
                }
            }
        }

        return amount;
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Item.ResearchUnlockCount = 50;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.UseSound = SoundID.Item4;
    }
}

public class ExpCandyXS : ExpCandy
{
    protected override int Points => 100;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 22;
        Item.height = 18;
    }
}

public class ExpCandyS : ExpCandy
{
    protected override int Points => 400;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 26;
        Item.height = 22;
    }
}

public class ExpCandyM : ExpCandy
{
    protected override int Points => 1500;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 24;
        Item.height = 22;
    }
}

public class ExpCandyL : ExpCandy
{
    protected override int Points => 4000;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 22;
        Item.height = 28;
    }
}

public class ExpCandyXL : ExpCandy
{
    protected override int Points => 10000;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 26;
        Item.height = 34;
    }
}

public class ExpCandyRarity : ModRarity
{
    public override Color RarityColor { get; } = ColorUtils.FromHexRGB(0x76C2F2);
}
