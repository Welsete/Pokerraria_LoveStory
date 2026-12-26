using Pokerraria.Content.NPCs.Town;
using EasyPacketsLib;
using Pokerraria.Core.Systems;
using Terraria.ModLoader.IO;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     Keeps track of which trainers (and Gym Leaders) a player has defeated, and their Pokémon League run.
/// </summary>
public class GymPlayer : ModPlayer
{
    /// <summary>
    ///     Internal names of the trainers this player has defeated at least once.
    /// </summary>
    public HashSet<string> Badges { get; } = [];

    // The worlds each trainer was beaten in, and those where this player lost to them, as "world|name"
    private readonly HashSet<string> _wonIn = [], _lostIn = [];

    private static string Here(string name) => $"{Main.ActiveWorldFileData?.UniqueId}|{name}";

    /// <summary>
    ///     Whether this player beat a trainer in the world they are in. Badges go along to every world; this doesn't, so
    ///     each one has its scenes and its rewards again.
    /// </summary>
    public bool HasWonHere(string name) => _wonIn.Contains(Here(name));

    /// <summary>
    ///     This player beat a trainer in this world.
    /// </summary>
    /// <returns>Whether it's the first time here.</returns>
    public bool WinHere(string name) => _wonIn.Add(Here(name));

    /// <summary>
    ///     Whether this player lost to a trainer in the world they are in.
    /// </summary>
    public bool HasLostHere(string name) => _lostIn.Contains(Here(name));

    /// <summary>
    ///     This player lost to a trainer in this world.
    /// </summary>
    /// <returns>Whether it's the first time here.</returns>
    public bool LoseHere(string name) => _lostIn.Add(Here(name));

    /// <summary>
    ///     How many opponents of the current Elite Four run have been beaten (0 = no run going, 4 = only the
    ///     Champion left). Not saved: leaving the world ends the run, as does losing a battle.
    /// </summary>
    public int LeagueRunProgress { get; set; }

    /// <summary>
    ///     Every time this player became Champion: the date and the species in their party.
    /// </summary>
    public List<(DateTime Date, ushort[] Party)> HallOfFame { get; } = [];

    /// <summary>
    ///     This player's level limit as their game last sent it (see <see cref="LevelCap" />). Only used for other
    ///     players: the local player works theirs out from their badges.
    /// </summary>
    public int SyncedLevelCap { get; set; }

    private int _pendingSpawnType;
    private int _pendingSpawnTimer;

    /// <summary>
    ///     Summons a trainer next to this player after a short delay (the next opponent of a League run).
    /// </summary>
    public void ScheduleSpawn(int npcType, int delay)
    {
        _pendingSpawnType = npcType;
        _pendingSpawnTimer = delay;
    }

    public void CancelScheduledSpawn() => _pendingSpawnType = 0;

    /// <summary>
    ///     Forgets every badge, the current League run and the Hall of Fame (used by the test panel).
    /// </summary>
    public void ResetLeague()
    {
        Badges.Clear();
        _wonIn.Clear();
        _lostIn.Clear();
        HallOfFame.Clear();
        LeagueRunProgress = 0;
        CancelScheduledSpawn();
    }

    public override void OnEnterWorld()
    {
        TrainerNPC.ForgetTalks();
        NurseJoy.ForgetTalks();
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || _pendingSpawnType == 0)
            return;

        if (--_pendingSpawnTimer > 0)
            return;

        var type = _pendingSpawnType;
        _pendingSpawnType = 0;
        League.RequestSpawn(Player, type);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        Mod.SendPacket(new LevelCapRpc((byte)Player.whoAmI, (byte)LevelCap.Of(Player)), toWho, fromWho);
    }

    public override void CopyClientState(ModPlayer targetCopy)
    {
        ((GymPlayer)targetCopy).SyncedLevelCap = LevelCap.Of(Player);
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        var cap = LevelCap.Of(Player);
        if (((GymPlayer)clientPlayer).SyncedLevelCap != cap)
            Mod.SendPacket(new LevelCapRpc((byte)Player.whoAmI, (byte)cap), -1, Main.myPlayer, true);
    }

    public override void SaveData(TagCompound tag)
    {
        tag["badges"] = Badges.ToList();
        tag["wonIn"] = _wonIn.ToList();
        tag["lostIn"] = _lostIn.ToList();
        if (HallOfFame.Count > 0)
        {
            tag["hallOfFame"] = HallOfFame
                .Select(e => new TagCompound
                {
                    ["date"] = e.Date.ToBinary(),
                    ["party"] = e.Party.Select(id => (int)id).ToList()
                })
                .ToList();
        }
    }

    public override void LoadData(TagCompound tag)
    {
        Badges.Clear();
        foreach (var badge in tag.GetList<string>("badges"))
            Badges.Add(badge);

        _wonIn.Clear();
        foreach (var won in tag.GetList<string>("wonIn"))
            _wonIn.Add(won);

        _lostIn.Clear();
        foreach (var lost in tag.GetList<string>("lostIn"))
            _lostIn.Add(lost);

        HallOfFame.Clear();
        foreach (var entry in tag.GetList<TagCompound>("hallOfFame"))
        {
            var date = DateTime.FromBinary(entry.GetLong("date"));
            var party = entry.GetList<int>("party").Select(id => (ushort)id).ToArray();
            HallOfFame.Add((date, party));
        }
    }
}
