using Pokerraria.Content.GUI.Balloons;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     What a trainer has to say besides battling. It's all in their texts, so a trainer without them just greets:
///     <list type="bullet">
///         <item><c>Dialogue.Greeting</c>, <c>Again</c> (after losing to them here), <c>Rematch</c> (after winning here) and
///         <c>Stranger</c> (for someone who brings their badge from another world);</item>
///         <item><c>Talks.Before1</c>, 2..., <c>Talks.After1</c>... and <c>Talks.Stranger1</c>...: each with what the
///         player asks (<c>Ask</c>, a button) and the answer (<c>Say</c>). <c>Talks.Locked1</c>... come first for someone who
///         still can't challenge them.</item>
///     </list>
///     Those that touch the story follow <c>docs/PLOT_TWIST.md</c>.
/// </summary>
public abstract partial class TrainerNPC
{
    // What the player already asked, and what comes next
    private static readonly HashSet<string> Asked = [];
    private static string _topic;

    private enum Known : byte { Before, Again, After, Stranger }

    // How this player and this trainer know each other, in this world
    private Known KnownBy(Player player)
    {
        var gyms = player.GetModPlayer<GymPlayer>();
        return gyms.HasWonHere(Name) ? Known.After : gyms.Badges.Contains(Name) ? Known.Stranger : gyms.HasLostHere(Name) ? Known.Again : Known.Before;
    }

    /// <summary>
    ///     Nobody asked anything yet: another player came into a world.
    /// </summary>
    internal static void ForgetTalks() => Asked.Clear();

    private bool Says(string key) => Language.Exists(this.GetLocalizationKey(key));

    public override string GetChat()
    {
        var player = Main.LocalPlayer;
        FindTopic(player);
        if (_topic == null)
        {
            // Everything was told: it starts over
            var own = this.GetLocalizationKey("Talks.");
            Asked.RemoveWhere(topic => topic.StartsWith(own));
            FindTopic(player);
        }

        if (!CanChallenge(player))
            return Dialogue("Locked");
        return KnownBy(player) switch
        {
            Known.After => Dialogue("Rematch"),
            Known.Stranger => Dialogue(Says("Dialogue.Stranger") ? "Stranger" : "Rematch"),
            Known.Again when Says("Dialogue.Again") => Dialogue("Again"),
            _ => Dialogue("Greeting")
        };
    }

    /// <summary>
    ///     Whether what they'd talk about is there: some worlds don't have everything.
    /// </summary>
    /// <param name="topic">Its key, like "Before2".</param>
    protected virtual bool CanTell(string topic) => true;

    private void FindTopic(Player player)
    {
        _topic = null;
        foreach (var group in (ReadOnlySpan<string>)(KnownBy(player) switch { Known.After => ["After"], _ when !CanChallenge(player) => ["Locked", "Before"], Known.Stranger => ["Stranger", "Before"], _ => ["Before"] }))
        {
            for (var i = 1; Says($"Talks.{group}{i}.Say"); i++)
            {
                var topic = this.GetLocalizationKey($"Talks.{group}{i}");
                if (Asked.Contains(topic) || !CanTell(group + i))
                    continue;
                _topic = topic;
                return;
            }
        }
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("Mods.Pokerraria.NPCs.Trainers.BattleButton");
        if (_topic != null)
            button2 = Language.GetTextValue(_topic + ".Ask");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
        {
            TryStartBattle(Main.LocalPlayer);
            return;
        }

        if (_topic == null)
            return;
        Asked.Add(_topic);
        Main.npcChatText = Language.GetTextValue(_topic + ".Say", Main.LocalPlayer.name);
        FindTopic(Main.LocalPlayer);
    }

    /// <summary>
    ///     Which of their short lines they greet someone with who walks by (see <see cref="Talk" />).
    /// </summary>
    internal string HailFor(Player player) => KnownBy(player) switch
    {
        Known.After when Says("Barks.HailAfter1") => "HailAfter",
        Known.Stranger when Says("Barks.HailStranger1") => "HailStranger",
        _ => "Hail"
    };

    // They won
    private void Cheer(Player loser)
    {
        // The first time here isn't like the others
        var first = loser.GetModPlayer<GymPlayer>().LoseHere(Name) && KnownBy(loser) == Known.Again;
        Talk.Bark(NPC, first && Says("Barks.FirstVictory") ? "FirstVictory" : "Victory", true);
    }
}
