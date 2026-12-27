using Terraria.Audio;
using Terraria.ModLoader.IO;

namespace Pokerraria.Content.Items;

/// <summary>
///     While it's on, those of the team who stay out of a battle get half of its EXP between them, on top of what goes to
///     whoever fought. A right click turns it on or off.
/// </summary>
public sealed class ExpShare : KeyItem
{
    public bool Enabled;
    public override void SetDefaults()
    {
        base.SetDefaults();
        Enabled = true;
    }
    public override bool ConsumeItem(Player player) => false;
    public override bool CanRightClick() => true;
    public override void RightClick(Player player)
    {
        Enabled = !Enabled;
        SoundEngine.PlaySound(SoundID.Unlock with { Pitch = Enabled ? 0.2f : -0.3f });
        // shift + right click to open exp share settings UI
        // (probably in client config if not its own UI)
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);
        tooltips.Add(new TooltipLine(Mod, "ExpShareState", this.GetLocalizedValue(Enabled ? "On" : "Off"))
        {
            OverrideColor = Enabled ? new Color(110, 224, 110) : new Color(160, 160, 175)
        });
    }

    // Turned off, it looks it
    public override Color? GetAlpha(Color lightColor) => Enabled ? null : lightColor.MultiplyRGB(new Color(110, 110, 130));

    public override void SaveData(TagCompound tag)
    {
        if (!Enabled)
            tag["off"] = true;
    }

    public override void LoadData(TagCompound tag) => Enabled = !tag.GetBool("off");

    public override void NetSend(BinaryWriter writer) => writer.Write(Enabled);

    public override void NetReceive(BinaryReader reader) => Enabled = reader.ReadBoolean();

    public override void UpdateInventory(Player player)
    {
        if (Enabled)
            player.Pokerraria().ExpShareOn = true;
    }
}

public struct ExpShareSettings
{
    private float BaseMultiplier = 1f;
    private readonly byte[] _reverseAmounts = new byte[6];
    public readonly float[] RelativePercentages = new float[6];
    public readonly bool[] Disabled = new bool[6];
    public ExpShareSettings()
    {

    }
    public ExpShareSettings(float mult)
    {
        BaseMultiplier = mult;
    }
    public readonly float this[int i]
    {
        get => RelativePercentages[i];
        set => RelativePercentages[i] = ReverseFromPercentage(value);
    }
    private static byte ReverseFromPercentage(float initialPercentage)
    {
        initialPercentage = Math.Clamp(initialPercentage, 0f, 1f);
        return (byte)(byte.MaxValue - (byte)(initialPercentage * byte.MaxValue));
    }
    /// <summary>
    ///     Recalculates the relative percentages (real EXP multipliers) based on the given <see cref="TerramonPlayer.Party"/>
    /// </summary>
    /// <param name="p">The <see cref="TerramonPlayer.Party"/> to base the calculations on</param>
    /// <param name="countParticipants">
    ///     Controls how Pokémon are counted based on their participation in the battle
    ///     <list type="bullet">
    ///         <item>
    ///             <see langword="true"/>: Only Pokémon who participated in battle are counted
    ///         </item>
    ///         <item>
    ///             <see langword="false"/>: Only Pokémon who didn't participate in battle are counted
    ///         </item>
    ///         <item>
    ///             <see langword="null"/>: Both are counted.
    ///         </item>
    ///     </list>
    /// </param>
    public readonly void Recalculate(PokemonData[] p, bool? countParticipants)
    {
        var sum = 0;

        for (int i = 0; i < _reverseAmounts.Length; i++)
        {
            var mon = p[i];
            if (!Disabled[i] && mon != null &&
                mon.Status != NonVolatileStatus.Fnt &&
                (countParticipants.HasValue ? countParticipants.Value == mon.Participated : true))
            {
                var amt = byte.MaxValue - _reverseAmounts[i];
                sum += amt;
                RelativePercentages[i] = amt;
                continue;
            }
            RelativePercentages[i] = 0f;
        }

        if (sum == 0)
            return;

        for (int i = 0; i < _reverseAmounts.Length; i++)
        {
            ref var relativePercentage = ref RelativePercentages[i];
            relativePercentage = relativePercentage / sum * BaseMultiplier;
        }
    }
}