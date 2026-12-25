using Pokerraria.Content.Buffs;
using Pokerraria.Content.Commands;
using Pokerraria.Content.GUI;
using Pokerraria.Content.Items;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Systems;
using Terraria.GameInput;
using Terraria.ModLoader.IO;

namespace Pokerraria.Content.LoveStory;

/// <summary>
///     What a player has found of the LoveStory: the diary pages read so far. Saved with the character.
/// </summary>
public class JournalPlayer : ModPlayer
{
    /// <summary>
    ///     How long "Story time" (no enemies spawn) lasts after reading a page: one minute.
    /// </summary>
    public const int StoryTimeTicks = 60 * 60;

    /// <summary>
    ///     Ids (see <see cref="Journal.Pages" />) of the pages this player has read.
    /// </summary>
    public HashSet<string> Pages { get; } = [];

    /// <summary>
    ///     Whether this player has seen the sky crack open (see <see cref="SkyRift" />).
    /// </summary>
    public bool RiftSeen { get; set; }

    /// <summary>
    ///     The echoes this player has seen (see <see cref="Echoes" />).
    /// </summary>
    public HashSet<string> EchoesSeen { get; } = [];

    private bool _prologueGiven;

    /// <summary>
    ///     Where each page was read ("worldId|page"): what a page brings (see <see cref="SkyRift" />) only happens there.
    /// </summary>
    private readonly HashSet<string> _readIn = [];

    // Saved before the worlds were kept: they're worked out once, when the character enters a world
    private bool _worldsUnknown;

    private static string World => Main.ActiveWorldFileData?.UniqueId.ToString() ?? "";

    /// <summary>
    ///     Whether this player read that page in the world they're in.
    /// </summary>
    public bool ReadHere(string id) => _readIn.Contains(World + "|" + id);

    /// <summary>
    ///     Pages handed out in a Gym because its world has no dungeon to find them in (see <see cref="PostUpdate" />).
    /// </summary>
    private readonly HashSet<string> _handedOut = [];

    private int _checkTimer;

    /// <summary>
    ///     Reads a diary page: keeps it in the journal, starts Story time and opens the journal on it.
    /// </summary>
    public void ReadPage(string id)
    {
        var isNew = Pages.Add(id);
        Player.AddBuff(ModContent.BuffType<StoryTime>(), StoryTimeTicks);
        if (Player.whoAmI != Main.myPlayer)
            return;
        _readIn.Add(World + "|" + id);
        if (isNew)
            Main.NewText(Journal.Text("NewPage", Journal.PageTitle(id)), TerramonCommand.ChatColorYellow);
        // The first time, the page's film (if it has one) comes before the journal opens on it
        if (isNew)
            Cutscenes.Play(id, () => JournalUI.OpenPage(id));
        else
            JournalUI.OpenPage(id);
    }

    /// <summary>
    ///     Forgets every page and gives the prologue again next time (used by the test panel).
    /// </summary>
    public void Reset()
    {
        Pages.Clear();
        _handedOut.Clear();
        EchoesSeen.Clear();
        _readIn.Clear();
        RiftSeen = false;
        _prologueGiven = false;
    }

    /// <summary>
    ///     Worlds made before the Gym dungeons (and every world, for Misty, until hers exists) have nowhere to find the
    ///     Brock and Misty pages: walking into the Gym hands the page over once.
    /// </summary>
    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || ++_checkTimer < 60)
            return;
        _checkTimer = 0;
        var feet = Player.Bottom.ToTileCoordinates();
        if (BrockGymSystem.Exists && !BrockGymSystem.HasDungeon && BrockGymSystem.Interior.Contains(feet))
            HandOut("Brock");
        if (MistyGymSystem.Exists && MistyGymSystem.Interior.Contains(feet))
            HandOut("Misty");
    }

    private void HandOut(string id)
    {
        if (Pages.Contains(id) || !_handedOut.Add(id))
            return;
        Player.QuickSpawnItem(Player.GetSource_GiftOrReward(), DiaryPage.ItemType(id));
        Main.NewText(Journal.Text("PageInGym"), TerramonCommand.ChatColorYellow);
    }

    public override void OnEnterWorld()
    {
        // Misty's page is only handed out in her Gym: the worlds where this character found it are where it was read
        if (_worldsUnknown && Pages.Contains("Misty"))
        {
            foreach (var world in Player.GetModPlayer<DiscoveryPlayer>().WorldsWith("MistyGym"))
                _readIn.Add(world + "|Misty");
        }

        _worldsUnknown = false;

        // The first page is waiting in the bag of every new character
        if (_prologueGiven)
            return;
        _prologueGiven = true;
        Player.QuickSpawnItem(Player.GetSource_GiftOrReward(), DiaryPage.ItemType("Prologue"));
        Main.NewText(Journal.Text("FirstPageHint"), TerramonCommand.ChatColorYellow);
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (KeybindSystem.JournalKeybind.JustPressed)
            JournalUI.Toggle();
    }

    public override void SaveData(TagCompound tag)
    {
        tag["pages"] = Pages.ToList();
        tag["prologueGiven"] = _prologueGiven;
        tag["handedOut"] = _handedOut.ToList();
        tag["echoesSeen"] = EchoesSeen.ToList();
        tag["riftSeen"] = RiftSeen;
        tag["readIn"] = _readIn.ToList();
    }

    public override void LoadData(TagCompound tag)
    {
        Pages.Clear();
        foreach (var id in tag.GetList<string>("pages"))
            Pages.Add(id);
        _prologueGiven = tag.GetBool("prologueGiven");
        _handedOut.Clear();
        foreach (var id in tag.GetList<string>("handedOut"))
            _handedOut.Add(id);
        EchoesSeen.Clear();
        foreach (var id in tag.GetList<string>("echoesSeen"))
            EchoesSeen.Add(id);
        RiftSeen = tag.GetBool("riftSeen");
        _readIn.Clear();
        foreach (var entry in tag.GetList<string>("readIn"))
            _readIn.Add(entry);
        _worldsUnknown = !tag.ContainsKey("readIn");
    }
}
