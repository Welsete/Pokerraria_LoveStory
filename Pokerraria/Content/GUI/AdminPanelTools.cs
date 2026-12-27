using Pokerraria.Content.Cinema;
using Pokerraria.Content.Commands;
using Pokerraria.Content.Configs;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;
using Pokerraria.Content.Items;
using Pokerraria.Content.Items.PokeBalls;
using Pokerraria.Content.LoveStory;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Content.Scenes;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Battling.BattlePackets.Messages;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Core.Systems;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Localization;

namespace Pokerraria.Content.GUI;

// What there is in the test panel, and what each thing does
public sealed partial class AdminPanelUI
{
    private static AdminCheatPlayer Tester => Main.LocalPlayer.GetModPlayer<AdminCheatPlayer>();

    private static Page[] MakePages() =>
    [
        new("TabPokemon", ModContent.ItemType<PokeBallItem>(), [
            new("SectionTeam", [
                new("HealParty", HealParty),
                new("LevelUp1", () => LevelUpActive(1)),
                new("LevelUp5", () => LevelUpActive(5)),
                new("LevelUp10", () => LevelUpActive(10)),
                new("EvolveActive", EvolveActive),
                new("PerfectIVs", PerfectIVs),
                new("ToggleShiny", ToggleShiny) { On = () => TerramonPlayer.LocalPlayer.GetActivePokemon()?.IsShiny == true },
                new("FaintActive", FaintActive)
            ]),
            new("SectionWild", [
                new("SpawnLocal", SpawnLocal),
                new("SpawnWild", SpawnWild),
                new("SpawnOnix", () => Spawn(NationalDexID.Onix)),
                new("SpawnLucario", () => Spawn(NationalDexID.Lucario)),
                new("SpawnVulpix", () => Spawn(NationalDexID.Vulpix)),
                new("ClearWild", ClearWild)
            ]),
            new("SectionGive", [
                new("GiveItems", GiveItems),
                new("GiveHeldItems", GiveHeldItems),
                new("GiveStones", GiveEvolutionStones),
                new("GiveLucario", GiveLucario)
            ])
        ]),
        new("TabBattle", ModContent.ItemType<UltraBallItem>(), [
            new("SectionRules", [
                new("AlwaysObey", () => Cheats.AlwaysObey = !Cheats.AlwaysObey) { On = () => Cheats.AlwaysObey },
                new("NeverFaints", () => Cheats.NeverFaints = !Cheats.NeverFaints) { On = () => Cheats.NeverFaints },
                new("OneBlow", () => Cheats.OneBlow = !Cheats.OneBlow) { On = () => Cheats.OneBlow }
            ]),
            new("SectionFight", [
                new("HealBoth", () => Bend("for (const m of [own, foe]) { m.cureStatus(); m.heal(m.maxhp); battle.add('-heal', m, m.getHealth); }")),
                new("WeakFoe", () => Bend("if (foe.hp > 1) { foe.hp = 1; battle.add('-damage', foe, foe.getHealth); }")),
                new("ClearBattles", ClearBattles)
            ]),
            new("SectionStatus", [
                new("OnFoe", () => _onFoe = !_onFoe) { On = () => _onFoe },
                new("StatusBurn", () => Afflict("brn")),
                new("StatusPoison", () => Afflict("tox")),
                new("StatusParalysis", () => Afflict("par")),
                new("StatusSleep", () => Afflict("slp")),
                new("StatusFreeze", () => Afflict("frz")),
                new("StatusConfusion", () => BendTarget("it.removeVolatile('confusion'); it.addVolatile('confusion');")),
                new("StatusSeed", () => BendTarget("it.removeVolatile('leechseed'); it.addVolatile('leechseed', it === own ? foe : own);")),
                new("StatusCure", () => BendTarget("it.cureStatus(); it.removeVolatile('confusion'); if (it.volatiles['leechseed']) { it.removeVolatile('leechseed'); battle.add('-end', it, 'Leech Seed'); }"))
            ]),
            new("SectionStats", [
                new("StatsUp", () => BendTarget(Bump + "for (const s of ['atk', 'def', 'spa', 'spd', 'spe']) bump(s, 1);")),
                new("StatsDown", () => BendTarget(Bump + "for (const s of ['atk', 'def', 'spa', 'spd', 'spe']) bump(s, -1);")),
                new("AttackUp", () => BendTarget(Bump + "bump('atk', 2);")),
                new("DefenseUp", () => BendTarget(Bump + "bump('def', 2);")),
                new("SpeedUp", () => BendTarget(Bump + "bump('spe', 2);")),
                new("AttackDown", () => BendTarget(Bump + "bump('atk', -1);")),
                new("DefenseDown", () => BendTarget(Bump + "bump('def', -1);")),
                new("SpeedDown", () => BendTarget(Bump + "bump('spe', -1);")),
                new("AccuracyDown", () => BendTarget(Bump + "bump('accuracy', -1);")),
                new("EvasionUp", () => BendTarget(Bump + "bump('evasion', 1);"))
            ]),
            new("SectionArena", [
                new("ArenaSun", () => Weather("sunnyday")),
                new("ArenaRain", () => Weather("raindance")),
                new("ArenaSand", () => Weather("sandstorm")),
                new("ArenaSnow", () => Weather("snowscape")),
                new("ArenaElectric", () => Terrain("electricterrain")),
                new("ArenaGrassy", () => Terrain("grassyterrain")),
                new("ArenaMisty", () => Terrain("mistyterrain")),
                new("ArenaPsychic", () => Terrain("psychicterrain")),
                new("ArenaClear", () => Bend("battle.field.clearWeather(); battle.field.clearTerrain(); for (const s of battle.sides) for (const id of Object.keys(s.sideConditions)) s.removeSideCondition(id);"))
            ]),
            new("SectionSides", [
                new("SideReflect", () => Side("reflect")),
                new("SideLightScreen", () => Side("lightscreen")),
                new("SideTailwind", () => Side("tailwind")),
                new("SideSafeguard", () => Side("safeguard")),
                new("SideRocks", () => Side("stealthrock")),
                new("SideSpikes", () => Side("spikes")),
                new("SideToxicSpikes", () => Side("toxicspikes")),
                new("SideWeb", () => Side("stickyweb"))
            ]),
            new("SectionMusic", [
                new("MusicVolume", () => Main.musicVolume = Main.musicVolume switch { < 0.3f => 0.4f, < 0.6f => 0.7f, < 0.95f => 1f, _ => 0f })
                {
                    On = () => Main.musicVolume > 0f, Named = () => Text("MusicVolume", (int)MathF.Round(Main.musicVolume * 100f))
                },
                Music("HearWild", BattleTrack.BattleWild),
                Music("HearTrainer", BattleTrack.BattleTrainer),
                Music("HearLeader1", BattleTrack.LeaderRise),
                Music("HearLeader2", BattleTrack.LeaderAwake),
                Music("HearLeader3", BattleTrack.LeaderLast),
                Music("HearVictory", BattleTrack.Victory),
                Music("HearBadge", BattleTrack.VictoryLeader),
                Music("HearGym", BattleTrack.GymBrock),
                Music("HearCaves", BattleTrack.GymCaves)
            ])
        ]),
        new("TabGyms", ModContent.ItemType<BoulderBadge>(), [
            new("SectionBrock", [
                new("TeleportBrockEntrance", TeleportToBrockEntrance),
                new("TeleportBrockDungeon", TeleportToBrockDungeon),
                new("TeleportBrockGym", TeleportToBrockGym),
                new("TeleportCrackedFloor", TeleportToCrackedFloor),
                new("OpenGates", () => GymGates.Free = !GymGates.Free) { On = () => GymGates.Free },
                new("RebuildBrockGym", RebuildBrockGym),
                new("BuildBrockGym", BuildBrockGymHere)
            ]),
            new("SectionBrockScenes", [
                new("SceneChallenge", () => GymScenes.Preview(0)),
                new("SceneEntrance", () => GymScenes.Preview(1)),
                new("SceneRain", () => GymScenes.Preview(2)),
                new("SceneClash", () => GymScenes.Preview(3)),
                new("SceneVictory", () => GymScenes.Preview(4))
            ]),
            new("SectionMisty", [
                new("TeleportMistyGym", TeleportToMistyGym),
                new("BuildMistyGym", BuildMistyGymHere)
            ]),
            new("SectionOldBuildings", [
                new("RemoveOldBuildings", RemoveOldBuildings)
            ]),
            new("SectionLeague", [
                new("SpawnTrainer", SpawnSelectedTrainer)
                {
                    Next = () => _trainerIndex = (_trainerIndex + 1) % AllTrainers.Length,
                    Named = () => Text("SpawnTrainer", Lang.GetNPCNameValue(League.TrainerType(AllTrainers[_trainerIndex])))
                },
                new("NextBoss", AdvanceBossProgress),
                new("GiveBadges", GiveAllBadges),
                new("LeagueItems", GiveLeagueItems),
                new("ResetBadges", ResetBadges)
            ])
        ]),
        new("TabStory", DiaryPage.ItemType("Prologue"), [
            new("SectionDiary", [
                new("GiveDiaryPages", GiveDiaryPages),
                new("ResetJournal", ResetJournal),
                new("TestCutscene", TestCutscene)
            ]),
            new("SectionEvents", [
                new("ToggleSkyRift", ToggleSkyRift) { On = () => SkyRift.Forced },
                new("EchoWatches", () => Echoes.ShowNow(false)),
                new("EchoHides", () => Echoes.ShowNow(true)),
                new("EchoAcross", CenterDepth.CallWalker),
                new("CallOak", CallProfessorOak)
            ])
        ]),
        new("TabWorld", ItemID.WorldGlobe, [
            new("SectionTime", [
                new("ToggleTime", ToggleTime) { On = () => !Main.dayTime },
                new("ToggleRain", ToggleRain) { On = () => Main.raining }
            ]),
            new("SectionSky", [
                new("CallFlock", () => LookUp(LivingWorld.Flock)),
                new("CallLegend", () => LookUp(player => LivingWorld.Legend(player, true))),
                new("CallTornado", () => LookUp(LivingWorld.Tornado))
            ]),
            new("SectionCenter", [
                new("TeleportPokemonCenter", TeleportToPokemonCenter),
                new("RebuildPokemonCenter", RebuildPokemonCenter),
                new("BuildPokemonCenter", BuildPokemonCenterHere)
            ]),
            new("SectionAround", [
                new("KillHostiles", KillHostiles),
                new("RevealMap", RevealMap)
            ])
        ]),
        new("TabPlayer", ItemID.LifeCrystal, [
            new("SectionMe", [
                new("GodMode", () => Tester.GodMode = !Tester.GodMode) { On = () => Tester.GodMode },
                new("HealPlayer", HealPlayer)
            ]),
            new("SectionGo", [
                new("TeleportSpawn", TeleportToSpawn),
                new("TeleportCursor", TeleportToCursor) { On = () => Tester.TeleportOnClick },
                new("TeleportOnMap", () => AdminMapSystem.TeleportOnMap = !AdminMapSystem.TeleportOnMap) { On = () => AdminMapSystem.TeleportOnMap }
            ]),
            new("SectionGive", [
                new("GiveMoney", GiveMoney),
                new("GiveGear", GiveGear),
                new("GiveBossItems", GiveBossItems)
            ])
        ]),
        new("TabMoves", ItemID.SpellTome, [
            new("SectionPlayMoves", [
                new("PlayAllMoves", () => PlaySpriteMoves(SpriteMoves)),
                new("StopMoves", MoveVisuals.StopShowcase),
                new("MovesFromFoe", () => _showcaseFromFoe = !_showcaseFromFoe) { On = () => _showcaseFromFoe }
            ])
        ]),
        new("TabItems", ItemID.GoldChest, [])
    ];

    // Every item of the mod
    private static int[] Items => ModContent.GetContent<ModItem>().Where(item => item.Mod == Pokerraria.Instance).Select(item => item.Type).Order().ToArray();

    // One of the moves that have a drawing: a click plays it now, a right click teaches it
    private static Tool MoveTool(MoveID move) => new("Move", () => PlaySpriteMoves([move])) { Next = () => TeachSpriteMove(move), Named = () => MoveLearnUI.MoveName(move) };

    // One of the pieces of music, to listen to outside a battle
    private static Tool Music(string key, BattleTrack track) => new(key, () =>
    {
        if (BattleClient.LocalBattleOngoing || Main.musicVolume <= 0f)
            Main.NewText(Text(Main.musicVolume <= 0f ? "MusicMuted" : "MusicInBattle"), TerramonCommand.ChatColorRed);
        else
            BattleMusic.Listen(track);
    }) { On = () => BattleMusic.Track == track };

    /// <summary>
    ///     Every trainer in League order, for the trainer spawn button.
    /// </summary>
    private static readonly string[] AllTrainers = [..League.GymLeaders, ..League.EliteFourAndChampion];

    private static int _trainerIndex;

    #region The battle that's on

    // Who the conditions, the stats and the sides are for
    private static bool _onFoe = true;

    private const string Bump = "const bump = (stat, by) => { const was = it.boosts[stat]; it.boosts[stat] = Math.max(-6, Math.min(6, was + by)); " +
                                "const did = it.boosts[stat] - was; if (did) battle.add(did > 0 ? '-boost' : '-unboost', it, stat, '' + Math.abs(did)); }; ";

    private static void Bend(string script)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
        else if (BattlePlayback.LocalBusy || BattleManager.Instance?.Bend(BattleClient.LocalClient, script) != true)
            Main.NewText(Text("NeedsTurn"), TerramonCommand.ChatColorRed);
    }

    private static void BendTarget(string script) => Bend($"const it = {(_onFoe ? "foe" : "own")}; {script}");

    private static void Afflict(string status) => BendTarget($"if (it.status) it.clearStatus(); it.setStatus('{status}', it, null, true);");

    private static void Weather(string weather) => Bend($"battle.field.clearWeather(); battle.field.setWeather('{weather}', own);");

    private static void Terrain(string terrain) => Bend($"battle.field.setTerrain('{terrain}', own);");

    private static void Side(string condition) => BendTarget($"it.side.addSideCondition('{condition}', it);");

    #endregion

    private static void Say(string key, params object[] args)
        => Main.NewText(Text(key, args), TerramonCommand.ChatColorYellow);

    private static PokemonData GetActiveOrWarn()
    {
        var active = TerramonPlayer.LocalPlayer.GetActivePokemon();
        if (active == null)
            Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.NoActivePokemon"), TerramonCommand.ChatColorRed);
        return active;
    }

    private static void GiveDiaryPages()
    {
        var player = Main.LocalPlayer;
        foreach (var id in Journal.Pages)
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), DiaryPage.ItemType(id));
        Say("DiaryPagesGiven", Journal.Pages.Length);
    }

    private static void ResetJournal()
    {
        Main.LocalPlayer.GetModPlayer<JournalPlayer>().Reset();
        Say("JournalReset");
    }

    private static void TestCutscene()
    {
        var ui = UILoader.GetUIState<AdminPanelUI>();
        ui.Visible = false;
        Cutscenes.Play(Journal.Pages[0], () => ui.Visible = true, true);
    }

    private static void ToggleSkyRift()
    {
        if (!SkyRift.Forced && Main.dayTime && Main.netMode == NetmodeID.MultiplayerClient)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        var on = SkyRift.Toggle();
        if (on && Main.dayTime)
        {
            Main.dayTime = false;
            Main.time = 0;
        }

        Say(on ? "SkyRiftOn" : "SkyRiftOff");
    }

    private static void HealParty()
    {
        var healed = 0;
        foreach (var data in TerramonPlayer.LocalPlayer.Party)
        {
            if (data == null)
                continue;
            data.HP = data.MaxHP;
            data.Status = NonVolatileStatus.None;
            data.RestorePP();
            healed++;
        }

        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Commands.Heal.Success", healed), TerramonCommand.ChatColorYellow);
    }

    private static void LevelUpActive(int levels)
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        for (var i = 0; i < levels && data.LevelUp(); i++)
        {
        }

        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.RareCandyUse", data.DisplayName, data.Level),
            TerramonCommand.ChatColorYellow);
        // The party growth check then evolves it (if it reached its level) and teaches the new moves
    }

    /// <summary>
    ///     Evolves the active Pokémon into its next level-up evolution, whatever its level.
    /// </summary>
    private static void EvolveActive()
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        var evolution = Pokerraria.DatabaseV2.GetEvolutionAtLevel(data.ID, byte.MaxValue);
        if (evolution == 0)
        {
            Say("NoEvolution", data.DisplayName);
            return;
        }

        // The evolution sequence says what it evolved into once the new form is revealed
        data.EvolveInto(evolution);
        TerramonPlayer.LocalPlayer.UpdatePokedex(evolution, PokedexEntryStatus.Registered, shiny: data.IsShiny);
        SoundEngine.PlaySound(SoundID.Item4);
    }

    private static void PerfectIVs()
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        var oldMaxHP = data.MaxHP;
        data.IVs = new PokemonIVs(31, 31, 31, 31, 31, 31);
        data.HP = (ushort)Math.Clamp(data.HP + data.MaxHP - oldMaxHP, 0, data.MaxHP);
        Say("PerfectIVsDone", data.DisplayName);
    }

    /// <summary>
    ///     Every move that has its own drawn animation (Assets/Moves), by name.
    /// </summary>
    private static MoveID[] SpriteMoves => Enum.GetValues<MoveID>()
        .Where(m => m != MoveID.None && (ModContent.HasAsset($"Pokerraria/Assets/Moves/{m}") ||
                                         ModContent.HasAsset($"Pokerraria/Assets/Moves/Charge/{m}")))
        .Distinct()
        .OrderBy(m => MoveLearnUI.MoveName(m))
        .ToArray();

    private static bool _showcaseFromFoe;

    /// <summary>
    ///     The side the test animations are played from: yours, or the foe's to see them going the other way.
    /// </summary>
    private static BattleSide ShowcaseSideOrWarn()
    {
        var side = TerramonPlayer.LocalPlayer.BattleClient?.Side;
        if (side?.Provider == null || side.Opposite?.Provider == null)
        {
            Main.NewText(Text("MovesNeedBattle"), TerramonCommand.ChatColorRed);
            return null;
        }

        return _showcaseFromFoe ? side.Opposite : side;
    }

    private static void PlaySpriteMoves(IReadOnlyList<MoveID> moves)
    {
        if (ShowcaseSideOrWarn() is not { } side)
            return;
        MoveVisuals.PlayShowcase(side, moves.Select((m, i) =>
            ((ushort)m, moves.Count == 1 ? MoveLearnUI.MoveName(m) : $"{MoveLearnUI.MoveName(m)} ({i + 1}/{moves.Count})")));
    }

    private static void TeachSpriteMove(MoveID move)
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        data.SetMove(0, move);
        Say("TeachSpriteMoveDone", data.DisplayName, MoveLearnUI.MoveName(move));
    }

    private static void ToggleShiny()
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        data.IsShiny = !data.IsShiny;
        Say(data.IsShiny ? "ShinyOn" : "ShinyOff", data.DisplayName);
    }

    private static void GiveHeldItems()
    {
        var player = Main.LocalPlayer;
        foreach (var item in ModContent.GetContent<BattleHeldItem>())
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), item.Type);
        Say("HeldItemsGiven");
    }

    private static void GiveEvolutionStones()
    {
        var player = Main.LocalPlayer;
        foreach (var item in ModContent.GetContent<EvolutionaryItem>())
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), item.Type, 3);
        Say("StonesGiven");
    }

    #region Terraria

    private static void ToggleTime()
    {
        // Jump to 4:30 in the morning or 7:30 at night
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        Main.dayTime = !Main.dayTime;
        Main.time = 0;
        Say(Main.dayTime ? "NowDay" : "NowNight");
    }

    private static void ToggleRain()
    {
        if (Main.raining)
            Main.StopRain();
        else
            Main.StartRain();
        Say(Main.raining ? "RainOn" : "RainOff");
    }

    private static void HealPlayer()
    {
        var player = Main.LocalPlayer;
        player.statLife = player.statLifeMax2;
        player.statMana = player.statManaMax2;
        for (var i = 0; i < Player.MaxBuffs; i++)
        {
            if (player.buffType[i] > 0 && Main.debuff[player.buffType[i]])
                player.DelBuff(i--);
        }

        player.HealEffect(player.statLifeMax2);
        Say("PlayerHealed");
    }

    private static void TeleportTo(Vector2 worldPosition)
    {
        var player = Main.LocalPlayer;
        var position = worldPosition - new Vector2(player.width / 2f, player.height);
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI, position.X, position.Y,
                TeleportationStyleID.RodOfDiscord);
    }

    private static void TeleportToSpawn()
    {
        var player = Main.LocalPlayer;
        var spawn = player.SpawnX >= 0 && player.SpawnY >= 0
            ? new Point(player.SpawnX, player.SpawnY)
            : new Point(Main.spawnTileX, Main.spawnTileY);
        TeleportTo(spawn.ToWorldCoordinates(8f, 0f));
    }

    /// <summary>
    ///     The next click in the world teleports there (see <see cref="AdminCheatPlayer" />).
    /// </summary>
    private static void TeleportToCursor()
    {
        Main.LocalPlayer.GetModPlayer<AdminCheatPlayer>().TeleportOnClick = true;
        Say("ClickToTeleport");
    }

    public static void TeleportPlayerTo(Vector2 worldPosition) => TeleportTo(worldPosition);

    private static void KillHostiles()
    {
        var killed = 0;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.townNPC || npc.dontTakeDamage || npc.ModNPC is PokemonNPC or TrainerNPC ||
                npc.Distance(Main.LocalPlayer.Center) > 16f * 120f)
                continue;
            npc.SimpleStrikeNPC(npc.lifeMax * 10, 0, noPlayerInteraction: true);
            killed++;
        }

        Say("HostilesKilled", killed);
    }

    private static void GiveMoney()
    {
        var player = Main.LocalPlayer;
        player.QuickSpawnItem(player.GetSource_GiftOrReward(), ItemID.PlatinumCoin, 10);
        Say("MoneyGiven");
    }

    private static void GiveGear()
    {
        var player = Main.LocalPlayer;
        var source = player.GetSource_GiftOrReward();
        foreach (var type in new[]
                 {
                     ItemID.Shellphone, ItemID.LunarHook, ItemID.TerrasparkBoots, ItemID.FishronWings,
                     ItemID.LaserDrill, ItemID.Torch
                 })
            player.QuickSpawnItem(source, type, type == ItemID.Torch ? 99 : 1);
        Say("GearGiven");
    }

    private static void GiveBossItems()
    {
        var player = Main.LocalPlayer;
        var source = player.GetSource_GiftOrReward();
        foreach (var type in new[]
                 {
                     ItemID.SlimeCrown, ItemID.SuspiciousLookingEye, ItemID.WormFood, ItemID.BloodySpine,
                     ItemID.Abeemination, ItemID.DeerThing, ItemID.GuideVoodooDoll, ItemID.QueenSlimeCrystal,
                     ItemID.MechanicalEye, ItemID.MechanicalWorm, ItemID.MechanicalSkull, ItemID.LihzahrdPowerCell,
                     ItemID.TruffleWorm, ItemID.CelestialSigil
                 })
            player.QuickSpawnItem(source, type);
        Say("BossItemsGiven");
    }

    // Shows something of the living world in the sky, or says why it can't be seen
    private static void LookUp(Action<Player> call)
    {
        var player = Main.LocalPlayer;
        if (ClientConfig.Instance.LivingWorld == LivingWorldAmount.Off)
            Say("LivingWorldOff");
        else if (player.Center.Y / 16f >= Main.worldSurface)
            Say("LookUpOutside");
        else
        {
            call(player);
            Say("LookUp");
        }
    }

    private static void RevealMap()
    {
        for (var x = 0; x < Main.maxTilesX; x++)
        {
            for (var y = 0; y < Main.maxTilesY; y++)
            {
                if (WorldGen.InWorld(x, y))
                    Main.Map.Update(x, y, 255);
            }
        }

        Main.refreshMap = true;
        Say("MapRevealed");
    }

    #endregion

    private static void FaintActive()
    {
        var data = GetActiveOrWarn();
        if (data == null)
            return;
        data.HP = 0;
        data.Faint();
    }

    private static void GiveItems()
    {
        var player = Main.LocalPlayer;
        var source = player.GetSource_GiftOrReward();
        player.QuickSpawnItem(source, ModContent.ItemType<PokeBallItem>(), 10);
        player.QuickSpawnItem(source, ModContent.ItemType<UltraBallItem>(), 5);
        player.QuickSpawnItem(source, ModContent.ItemType<MasterBallItem>());
        player.QuickSpawnItem(source, ModContent.ItemType<Potion>(), 5);
        player.QuickSpawnItem(source, ModContent.ItemType<Ether>(), 5);
        player.QuickSpawnItem(source, ModContent.ItemType<Revive>(), 5);
        player.QuickSpawnItem(source, ModContent.ItemType<RareCandy>(), 10);
        Say("ItemsGiven");
    }

    private static Vector2 InFrontOfPlayer()
    {
        var player = Main.LocalPlayer;
        return player.Bottom + new Vector2(player.direction * 64f, 0f);
    }

    private static void SpawnWild()
    {
        var types = PokemonEntityLoader.IDToNPCType.Values.ToArray();
        if (types.Length == 0)
            return;
        var pos = InFrontOfPlayer();
        NPC.NewNPC(Main.LocalPlayer.GetSource_FromThis(), (int)pos.X, (int)pos.Y, Main.rand.Next(types));
    }

    // As the game draws the wild ones of where the player is
    private static void SpawnLocal()
    {
        var at = Main.LocalPlayer.Center.ToTileCoordinates();
        var level = WildPokemonLevels.RollLevel(at.X, at.Y);
        var roll = Main.rand.NextFloat();
        foreach (var (id, part) in WildPlaces.Around(Main.LocalPlayer, level))
        {
            roll -= part;
            if (roll > 0f || !PokemonEntityLoader.IDToNPCType.TryGetValue(WildPokemonLevels.GetStageForLevel(id, level), out var type))
                continue;
            var pos = InFrontOfPlayer();
            WildPokemonLevels.SetPendingSpawnLevel(level);
            NPC.NewNPC(new EntitySource_SpawnNPC(), (int)pos.X, (int)pos.Y, type);
            return;
        }
    }

    private static void Spawn(ushort species)
    {
        if (!PokemonEntityLoader.IDToNPCType.TryGetValue(species, out var type))
            return;
        var pos = InFrontOfPlayer();
        NPC.NewNPC(Main.LocalPlayer.GetSource_FromThis(), (int)pos.X, (int)pos.Y, type);
    }

    private static void GiveLucario()
    {
        var player = TerramonPlayer.LocalPlayer;
        var data = PokemonData.Create(NationalDexID.Lucario, 30).CaughtBy(player.Player).Build();
        Say(player.AddPartyPokemon(data, out _) ? "LucarioGiven" : "PartyFull");
    }

    private static void ClearWild()
    {
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is PokemonNPC { BattleClient.Foe: null })
                npc.active = false;
        }
    }

    private static void SpawnSelectedTrainer()
    {
        // Goes through the server in multiplayer, like the challenge items
        League.RequestSpawn(Main.LocalPlayer, League.TrainerType(AllTrainers[_trainerIndex]));
    }

    /// <summary>
    ///     The bosses that unlock each step of the League, in order. Only changes this game's flags (meant for
    ///     singleplayer testing).
    /// </summary>
    private static readonly (string Key, Func<bool> IsDowned, Action Down)[] BossSteps =
    [
        ("EyeOfCthulhu", () => NPC.downedBoss1, () => NPC.downedBoss1 = true),
        ("EvilBoss", () => NPC.downedBoss2, () => NPC.downedBoss2 = true),
        ("Skeletron", () => NPC.downedBoss3, () => NPC.downedBoss3 = true),
        ("WallOfFlesh", () => Main.hardMode, () => Main.hardMode = true),
        ("AnyMech", () => NPC.downedMechBossAny, () => NPC.downedMechBoss1 = NPC.downedMechBossAny = true),
        ("AllMechs", () => NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3,
            () => NPC.downedMechBoss1 = NPC.downedMechBoss2 = NPC.downedMechBoss3 = NPC.downedMechBossAny = true),
        ("Plantera", () => NPC.downedPlantBoss, () => NPC.downedPlantBoss = true),
        ("Golem", () => NPC.downedGolemBoss, () => NPC.downedGolemBoss = true),
        ("Cultist", () => NPC.downedAncientCultist, () => NPC.downedAncientCultist = true),
        ("MoonLord", () => NPC.downedMoonlord, () => NPC.downedMoonlord = true)
    ];

    private static void AdvanceBossProgress()
    {
        foreach (var (key, isDowned, down) in BossSteps)
        {
            if (isDowned())
                continue;
            down();
            Say("BossDowned", Text("Boss." + key));
            return;
        }

        // Everything was already defeated: start over
        NPC.downedBoss1 = NPC.downedBoss2 = NPC.downedBoss3 = Main.hardMode = false;
        NPC.downedMechBoss1 = NPC.downedMechBoss2 = NPC.downedMechBoss3 = NPC.downedMechBossAny = false;
        NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedAncientCultist = NPC.downedMoonlord = false;
        Say("BossesReset");
    }

    private static void GiveAllBadges()
    {
        var player = Main.LocalPlayer;
        var badges = player.GetModPlayer<GymPlayer>().Badges;
        foreach (var name in League.GymLeaders)
        {
            badges.Add(name);

            // Hand over the badge items too, so the Badge Case can be checked
            var badgeType = BadgeTypeOf(name);
            if (badgeType > 0 && !player.HasItem(badgeType))
                player.QuickSpawnItem(player.GetSource_GiftOrReward(), badgeType);
        }

        Say("BadgesGiven");
    }

    private static int BadgeTypeOf(string leader) => leader switch
    {
        "Brock" => ModContent.ItemType<BoulderBadge>(),
        "Misty" => ModContent.ItemType<CascadeBadge>(),
        "LtSurge" => ModContent.ItemType<ThunderBadge>(),
        "Erika" => ModContent.ItemType<RainbowBadge>(),
        "Koga" => ModContent.ItemType<SoulBadge>(),
        "Sabrina" => ModContent.ItemType<MarshBadge>(),
        "Blaine" => ModContent.ItemType<VolcanoBadge>(),
        "Giovanni" => ModContent.ItemType<EarthBadge>(),
        _ => 0
    };

    private static void GiveLeagueItems()
    {
        var player = Main.LocalPlayer;
        foreach (var item in ModContent.GetContent<ChallengeItem>())
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), item.Type);
        Say("LeagueItemsGiven");
    }

    private static void ResetBadges()
    {
        Main.LocalPlayer.GetModPlayer<GymPlayer>().ResetLeague();
        Say("BadgesReset");
    }

    private static void ClearBattles()
    {
        new ResetEverythingStatement().Send();
        Say("BattlesCleared");
    }

    /// <summary>
    ///     Forgets that the player met Professor Oak and calls him over, to test his welcome.
    /// </summary>
    private static void CallProfessorOak()
    {
        Main.LocalPlayer.GetModPlayer<OakPlayer>().MetOak = false;
        ProfessorOak.RequestVisit(Main.LocalPlayer, test: true);
        Say("OakCalled");
    }

    private static void TeleportToBrockGym() => TeleportInBrockGym(BrockGymSystem.Exists, "NoBrockGym", BrockGymSystem.EntranceSpot);

    private static void TeleportToBrockEntrance() => TeleportInBrockGym(BrockGymSystem.Exists && BrockGymSystem.SurfaceEntrance != Point.Zero, "NoBrockGym", BrockGymSystem.OutsideSpot);

    private static void TeleportToBrockDungeon() => TeleportInBrockGym(BrockGymSystem.Exists && BrockGymSystem.HasDungeon, "NoBrockDungeon", BrockGymSystem.DungeonSpot);

    private static void TeleportInBrockGym(bool exists, string without, Vector2 feet)
    {
        if (!exists)
        {
            Main.NewText(Text(without), TerramonCommand.ChatColorRed);
            return;
        }

        var player = Main.LocalPlayer;
        var position = feet - new Vector2(player.width / 2f, player.height);
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI, position.X, position.Y,
                TeleportationStyleID.RodOfDiscord);
    }

    private static void TeleportToCrackedFloor()
    {
        if (BrockDungeonCellar.Closed() is not { } spot)
        {
            Main.NewText(Text("NoCrackedFloor"), TerramonCommand.ChatColorRed);
            return;
        }

        TeleportTo(new Vector2((spot.X - 2) * 16f, spot.Y * 16f));
    }

    /// <summary>
    ///     Builds Brock's Gym around the player, for worlds made before it existed. Singleplayer only, since the
    ///     tiles it changes aren't sent to other players.
    /// </summary>
    private static void BuildBrockGymHere()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        var player = Main.LocalPlayer;
        var feet = player.Bottom.ToTileCoordinates();
        var left = Math.Clamp(feet.X - 8, 60, Main.maxTilesX - BrockGymBuilder.Width - BrockGymBuilder.Beside - 60);
        var top = Math.Clamp(feet.Y - BrockGymBuilder.Height + 4, 60 + BrockGymBuilder.Over, Main.maxTilesY - BrockGymBuilder.Height - BrockGymBuilder.Under - 60);
        BrockGymBuilder.Build(left, top);
        TeleportToBrockGym();
        Say("BrockGymBuilt");
    }

    /// <summary>
    ///     Gives the Gym this world already has the looks of today's. Singleplayer only, like building one.
    /// </summary>
    private static void RebuildBrockGym()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        if (BattleClient.LocalBattleOngoing || !BrockGymBuilder.Rebuild())
        {
            Main.NewText(Text(BrockGymSystem.Exists ? "BrockGymNotRebuilt" : "NoBrockGym"), TerramonCommand.ChatColorRed);
            return;
        }

        // He goes back to his place, and the player to the door
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is Brock)
                npc.Bottom = BrockGymSystem.LeaderSpot.ToWorldCoordinates(8f, 0f);
        }

        TeleportToBrockGym();
        Say("BrockGymRebuilt");
    }

    /// <summary>
    ///     Takes out the small Gym and the League that the first worlds had on the surface. Singleplayer only, like the
    ///     others.
    /// </summary>
    private static void RemoveOldBuildings()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        if (GymBuildings.Remove() > 0)
            Say("OldBuildingsRemoved");
        else
            Main.NewText(Text("NoOldBuildings"), TerramonCommand.ChatColorRed);
    }

    private static void TeleportToMistyGym()
    {
        if (!MistyGymSystem.Exists)
        {
            Main.NewText(Text("NoMistyGym"), TerramonCommand.ChatColorRed);
            return;
        }

        var player = Main.LocalPlayer;
        var position = MistyGymSystem.EntranceSpot - new Vector2(player.width / 2f, player.height);
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI, position.X, position.Y,
                TeleportationStyleID.RodOfDiscord);
    }

    /// <summary>
    ///     Builds Misty's Gym with its floor where the player stands. Singleplayer only, like Brock's.
    /// </summary>
    private static void BuildMistyGymHere()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        var feet = Main.LocalPlayer.Bottom.ToTileCoordinates();
        var left = Math.Clamp(feet.X - MistyGymBuilder.Width / 2, 60, Main.maxTilesX - MistyGymBuilder.Width - 60);
        var top = Math.Clamp(feet.Y - 29, 60, Main.maxTilesY - MistyGymBuilder.Height - 60);
        MistyGymBuilder.Build(left, top);
        TeleportToMistyGym();
        Say("MistyGymBuilt");
    }

    private static void TeleportToPokemonCenter()
    {
        if (!PokemonCenterSystem.Exists)
        {
            Main.NewText(Text("NoPokemonCenter"), TerramonCommand.ChatColorRed);
            return;
        }

        var player = Main.LocalPlayer;
        var inside = PokemonCenterSystem.Interior;
        var position = new Point(inside.X + 3, inside.Bottom).ToWorldCoordinates(8f, 0f) -
                       new Vector2(player.width / 2f, player.height);
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI, position.X, position.Y,
                TeleportationStyleID.RodOfDiscord);
    }

    /// <summary>
    ///     Builds the Center again where it is: worlds made until 0.6.1 get the one that came from Viridian. Singleplayer
    ///     only, like the others.
    /// </summary>
    private static void RebuildPokemonCenter()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        if (!PokemonCenterSystem.Exists)
        {
            Main.NewText(Text("NoPokemonCenter"), TerramonCommand.ChatColorRed);
            return;
        }

        PokemonCenterBuilder.Renew();
        TeleportToPokemonCenter();
        Say("PokemonCenterRebuilt");
    }

    /// <summary>
    ///     Builds the Pokémon Center with its floor under the player's feet, for worlds made before it existed.
    ///     Singleplayer only, like Brock's Gym.
    /// </summary>
    private static void BuildPokemonCenterHere()
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Main.NewText(Text("SingleplayerOnly"), TerramonCommand.ChatColorRed);
            return;
        }

        var feet = Main.LocalPlayer.Bottom.ToTileCoordinates();
        var left = Math.Clamp(feet.X - PokemonCenterBuilder.Width / 2, 60, Main.maxTilesX - PokemonCenterBuilder.Width - 60);
        var floor = Math.Clamp(feet.Y, PokemonCenterBuilder.Height + 60, Main.maxTilesY - 100);
        PokemonCenterBuilder.Build(left, floor);
        TeleportToPokemonCenter();
        Say("PokemonCenterBuilt");
    }
}
