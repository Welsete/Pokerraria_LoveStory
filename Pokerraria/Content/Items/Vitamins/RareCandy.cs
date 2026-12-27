using Pokerraria.Content.Configs;
using Pokerraria.Core.Systems.PokemonDirectUseSystem;
using Pokerraria.Helpers;
using Terraria.Audio;
using Terraria.Localization;

namespace Pokerraria.Content.Items;

public class RareCandy : Vitamin, IPokemonDirectUse
{
    protected override int UseRarity { get; } = ModContent.RarityType<RareCandyRarity>();

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Item.ResearchUnlockCount = 50;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 28;
        Item.height = 28;
    }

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

        // Level up as many times as possible given the amount used
        var oldLevel = data.Level;
        var origSpecies = data.ID;
        ushort queuedEvolution = 0;
        var evolutions = new List<ushort>();
        for (var i = 0; i < amount && data.LevelUp(); i++)
        {
            // Check if the Pokémon is ready to evolve after leveling up
            queuedEvolution = data.GetQueuedEvolution(EvolutionTrigger.LevelUp);
            if (!fastEvolution || queuedEvolution == 0 || evolutions.Contains(queuedEvolution)) continue;
            evolutions.Add(queuedEvolution);
            data.EvolveInto(queuedEvolution);
            queuedEvolution = 0;
        }

        data.ID = origSpecies; // Reset the ID to the original species (hacky)
        data.PendingEvolutionCheck = false; // Evolution is handled right here; new moves are learned by the player

        Main.NewText(
            Language.GetTextValue("Mods.Pokerraria.Misc.RareCandyUse", data.DisplayName, data.Level));

        // Visual feedback effects
        CombatText.NewText(player.getRect(), Color.White,
            $"{Language.GetTextValue("Mods.Pokerraria.Battle.LevelLabel")} {oldLevel} > {data.Level}");
        SoundEngine.PlaySound(in SoundID.Item20);
        for (var j = 0; j < 40; j++)
        {
            var speed = Main.rand.NextVector2CircularEdge(1f, 1f);
            var d = Dust.NewDustPerfect(player.Center + speed * 26, DustID.FrostHydra);
            d.noGravity = true;
        }

        SoundEngine.PlaySound(in SoundID.Item4);

        if (evolutions.Count > 0) // Check if the Pokémon evolved
        {
            // The evolution sequence says what it evolved into (and plays the fanfare) at the reveal
            var modPlayer = player.Pokerraria();
            var showPokedexRegistrationMessages = clientConfig.ShowPokedexRegistrationMessages;
            // Iterate through all evolutions
            foreach (var evolution in evolutions)
            {
                var evolvedSpeciesName = Pokerraria.DatabaseV2.GetLocalizedPokemonNameDirect(evolution);
                data.EvolveInto(evolution);
                var justRegistered =
                    modPlayer.UpdatePokedex(evolution, PokedexEntryStatus.Registered, shiny: data.IsShiny);
                if (!justRegistered || !showPokedexRegistrationMessages)
                    continue;
                Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.PokedexRegistered", evolvedSpeciesName),
                    new Color(159, 162, 173));
            }
        }
        else if (queuedEvolution != 0) // Check if the Pokémon is ready to evolve
        {
            Main.NewText(
                Language.GetTextValue("Mods.Pokerraria.Misc.PokemonEvolutionReady", data.DisplayName),
                new Color(50, 255, 130));
        }

        return data.Level - oldLevel; // Actual amount of candies consumed (levels gained)
    }
}

public sealed class RareSweetfish : RareCandy
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ValuableItem.Pool.Add((ushort)Type, 0.1d);
    }
}

public sealed class RareCandyRarity : ModRarity
{
    public override Color RarityColor { get; } = ColorUtils.FromHexRGB(0x6299E5);
}
