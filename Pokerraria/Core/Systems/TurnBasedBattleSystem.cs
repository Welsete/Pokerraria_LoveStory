using ReLogic.OS;
using SharpCompress.Archives;
using SharpCompress.Archives.Zip;
using Showdown.NET;
using Showdown.NET.Definitions;
using Showdown.NET.Protocol;
using Showdown.NET.Simulator;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Battling;
using Terraria.Localization;
using Terraria.ModLoader.UI;

namespace Pokerraria.Core.Systems;

public sealed class TurnBasedBattleSystem : ModSystem
{
    /// <summary>
    ///     The internal name of the dependency mod that contains the platform-specific ClearScript V8 archives.
    /// </summary>
    private const string RuntimeDependency = "TmonRuntimes";

    private const string RuntimeArchiveDirectory = "Native";

    private static readonly string RuntimesSavePath = Path.Combine(Pokerraria.SavePath, "Runtimes");

    private static readonly Dictionary<PlatformType, (string Name, string Extension)> Runtimes = new()
    {
        [PlatformType.Windows] = ("ClearScriptV8.win-x64", ".dll"),
        [PlatformType.Linux] = ("ClearScriptV8.linux-x64", ".so"),
        [PlatformType.OSX] = ("ClearScriptV8.osx-arm64", ".dylib")
    };

    private static MemoryStream _showdownArchiveStream;

    public override void OnModLoad()
    {
        Pokerraria.Instance.Logger.Info("Loading turn-based battle system");

        // Ensure runtimes path exists
        Directory.CreateDirectory(RuntimesSavePath);

        var (runtimeName, extension) = Runtimes[Platform.Current.Type];
        var runtimeLibraryPath = Path.Combine(RuntimesSavePath, $"{runtimeName}{extension}");

        // Extract runtime to disk. The archives are shipped by the TmonRuntimes
        // dependency mod so Pokerraria itself doesn't carry the platform-specific binaries.
        if (!File.Exists(runtimeLibraryPath))
        {
            Pokerraria.Instance.Logger.Info($"Extracting {runtimeName} runtime...");

            var runtimeProvider = ModLoader.GetMod(RuntimeDependency);
            var runtimeArchivePath = $"{RuntimeArchiveDirectory}/{runtimeName}.zip";

            if (!runtimeProvider.FileExists(runtimeArchivePath))
                throw new FileNotFoundException(
                    $"The {RuntimeDependency} dependency mod is missing '{runtimeArchivePath}'.");

            using var runtimeArchiveStream = runtimeProvider.GetFileStream(runtimeArchivePath);
            using var zipArchive = ZipArchive.Open(runtimeArchiveStream);
            zipArchive.ExtractToDirectory(RuntimesSavePath);
        }

        // Load embedded Pokémon Showdown archive into memory
        using (var originalStream = Mod.GetFileStream("lib/pokemon-showdown.zip"))
        {
            _showdownArchiveStream = new MemoryStream();
            originalStream.CopyTo(_showdownArchiveStream);
            _showdownArchiveStream.Position = 0;
        }

        // ClearScript (what Showdown.NET uses to run PS) does a lot of trial and error
        Logging.IgnoreExceptionContents("Microsoft.ClearScript");

        // Initialize Showdown.NET runtime
        ShowdownHost.InitFromArchive(_showdownArchiveStream, RuntimesSavePath);

        // Warm up battle engine to reduce lag spikes later
        WarmUpBattleEngine();
    }

    /// <summary>
    ///     Simulates a battle start to warm up the battle engine. This helps reduce lag spikes when starting the first real battle later.
    /// </summary>
    private static void WarmUpBattleEngine()
    {
        Interface.loadMods.SubProgressText = Language.GetTextValue("Mods.Pokerraria.Misc.WarmingUpBattles");
        using BattleStream stream = new();
        stream.Write(ProtocolCodec.EncodeStartCommand(FormatID.Gen9CustomGame));
    }

    public override void Unload()
    {
        ShowdownHost.Unload();
        _showdownArchiveStream?.Dispose();
    }

    // Before the player is saved
    public override void PreSaveAndQuit() => LeaveBattle();

    // Also when the connection is lost, which happens on another thread
    public override void OnWorldUnload() => Main.QueueMainThreadAction(LeaveBattle);

    /// <summary>
    ///     A battle doesn't outlive the world it's fought in: what already happened in it counts, and nothing of it is left
    ///     for the next world.
    /// </summary>
    private static void LeaveBattle()
    {
        if (!Main.dedServ)
        {
            BattlePlayback.FlushAll();
            if (BattleClient.LocalClient is { } client && (client.Foe != null || client.State != ClientBattleState.None))
                client.BattleStopped();
            BattleUI.Forget();
        }

        BattleManager.Instance?.Forget();
    }
}

internal sealed class TurnBasedBattlePlayer : ModPlayer
{
    public override void OnEnterWorld()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            BattleManager.Instance ??= new BattleManager();
    }
}

internal sealed class TurnBasedBattleGlobalNPC : GlobalNPC
{
    public override bool? CanChat(NPC npc)
    {
        return BattleClient.LocalBattleOngoing ? false : null;
    }
}
