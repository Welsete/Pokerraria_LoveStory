using Microsoft.Xna.Framework.Audio;
using Pokerraria.Content.Cinema;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Core.Battling;
using Terraria.Audio;

namespace Pokerraria.Content.Scenes;

/// <summary>
///     The music of the battles, each piece named after its file in Sounds/Music (they are written in tools/music). Those of
///     a leader go from the first to the last as the battle does.
/// </summary>
public enum BattleTrack : byte { None, BattleWild, BattleTrainer, LeaderRise, LeaderAwake, LeaderLast, Victory, VictoryLeader, GymBrock, GymCaves }

/// <summary>
///     Which music plays in the local player's battles: one for wild Pokémon, one for trainers, and for a leader one that
///     changes with the battle. When it's won, the one that celebrates it goes on for a little longer.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class BattleMusic : ModSystem
{
    // Ticks that winning is celebrated for once the battle is over, and how much of its volume a piece that gives way loses
    // in each tick
    private const int Cheers = 300, LeaderCheers = 480;
    private const float Leaving = 0.05f;

    // A battle takes a moment to be on after its music starts
    private const int Grace = 120;

    private static BattleTrack _track;
    private static bool _alone; // Somebody is only listening to it
    private static float _level = 1f, _goal = 1f;
    private static int _since, _left;
    private static readonly List<int> _leaving = [];

    /// <summary>
    ///     What plays now, if it's one of these.
    /// </summary>
    internal static BattleTrack Track => _track;

    internal static bool Playing => _track != BattleTrack.None;

    /// <summary>
    ///     How loud it is, next to the volume the player chose.
    /// </summary>
    internal static float Level => _level;

    internal static int SlotOf(BattleTrack track) => MusicLoader.GetMusicSlot(Pokerraria.Instance, "Sounds/Music/" + (track == BattleTrack.None ? BattleTrack.BattleWild : track));

    /// <summary>
    ///     A battle starts.
    /// </summary>
    internal static void Start(IBattleProvider foe) => Play(foe is TrainerNPC trainer ? trainer.ThemeFor(null) : foe is TerramonPlayer ? BattleTrack.BattleTrainer : BattleTrack.BattleWild);

    /// <summary>
    ///     The local player won, or caught it.
    /// </summary>
    internal static void Celebrate(IBattleProvider foe)
    {
        // A scene may have started it already
        if (_track < BattleTrack.Victory)
            Play(foe is TrainerNPC trainer ? trainer.Fanfare : BattleTrack.Victory);
    }

    /// <summary>
    ///     What a scene of the gym wants to be heard.
    /// </summary>
    internal static void Follow(Tune tune)
    {
        _goal = tune == Tune.Quiet ? 0f : 1f;
        var track = tune switch { Tune.Awake => BattleTrack.LeaderAwake, Tune.Last => BattleTrack.LeaderLast, Tune.Won => BattleTrack.VictoryLeader, _ => _track };
        if (track != _track)
            Play(track);
    }

    /// <summary>
    ///     Plays one of them just to listen to it (from the test panel), or stops it.
    /// </summary>
    internal static void Listen(BattleTrack track)
    {
        if (BattleClient.LocalBattleOngoing)
            return;
        var stop = _alone && _track == track;
        if (stop)
            _track = BattleTrack.None;
        else
            Play(track);
        _alone = !stop;
    }

    private static void Play(BattleTrack track)
    {
        if (Main.dedServ)
            return;
        // Whatever was playing gives way fast: the two are never heard together for long
        if (Main.curMusic > 0 && Main.curMusic < Main.musicFade.Length && !_leaving.Contains(Main.curMusic))
            _leaving.Add(Main.curMusic);
        (_track, _alone, _level, _goal, _since) = (track, false, 1f, 1f, 0);
        _left = track == BattleTrack.VictoryLeader ? LeaderCheers : Cheers;
        var slot = SlotOf(track);
        _leaving.Remove(slot);
        if (Main.musicVolume <= 0f || Main.audioSystem is not LegacyAudioSystem audio || slot <= 0 || slot >= audio.AudioTracks.Length || audio.AudioTracks[slot] is not { } tape)
            return;
        // Always from its start, even if it was still leaving from the last time
        tape.Stop(AudioStopOptions.Immediate);
        tape.Reuse();
        tape.SetVariable("Volume", Main.musicVolume);
        tape.Play();
        Main.musicFade[slot] = 1f;
    }

    public override void OnWorldUnload() => Forget();

    private static void Forget()
    {
        (_track, _alone) = (BattleTrack.None, false);
        _leaving.Clear();
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
        {
            Forget();
            return;
        }

        for (var i = _leaving.Count - 1; i >= 0; i--)
        {
            ref var fade = ref Main.musicFade[_leaving[i]];
            fade = Math.Max(0f, fade - Leaving);
            if (fade <= 0f)
                _leaving.RemoveAt(i);
        }

        if (!Playing)
            return;
        _since++;
        var fighting = BattleClient.LocalBattleOngoing;
        if (_alone)
        {
            if (fighting)
                _track = BattleTrack.None;
            return;
        }

        // A scene that's cut doesn't leave it quiet
        if (!GymScenes.Playing)
            _goal = 1f;
        _level = _level < _goal ? Math.Min(_goal, _level + 0.05f) : Math.Max(_goal, _level - 0.03f);

        // Those who tell the battle in scenes change it there. Otherwise it follows whoever the foe has left
        if (fighting && _track < BattleTrack.Victory && BattleClient.LocalClient is { Foe: TrainerNPC trainer, Battle: { } field } && !BattleMoments.Follows(field) &&
            trainer.ThemeFor(field) is var now && now > _track)
            Play(now);
        if (!fighting && !GymScenes.Playing && _since > Grace && (_track < BattleTrack.Victory || --_left <= 0))
            _track = BattleTrack.None;
    }
}
