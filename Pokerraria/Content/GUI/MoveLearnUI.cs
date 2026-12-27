using Pokerraria.Content.Cinema;
using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.Common;
using Pokerraria.Content.GUI.Dex;
using Pokerraria.Content.GUI.Learn;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.LoveStory;
using Pokerraria.Core;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.Helpers;
using Pokerraria.ID;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Gamepad;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;
using S = Pokerraria.Content.GUI.TurnBased.BattleScreenPaint;

namespace Pokerraria.Content.GUI;

/// <summary>
///     The screen where a Pokémon that already knows four moves learns another one: the night over it, with a star for each
///     move it knows, and the new one that falls from the sky. The player picks the star that goes out. It's drawn by
///     <see cref="LearnPaint" />, in real screen pixels.
/// </summary>
public sealed class MoveLearnUI : SmartUIState
{
    // What can be pointed at, after the four moves it knows
    private const int Nothing = -1, Refuse = 4, Things = 5;

    // A click that was on its way as the screen opened was meant for something else
    private const int TooSoon = 34;

    private static PokemonData _pokemon;
    private static MoveID _move;
    private static bool _inventoryOpen;

    // While a move waits for a good moment: how long it has been calm and who was already told about it
    private static int _calm;
    private static (PokemonData Pokemon, MoveID Move) _told;

    private readonly LearnPaint.MoveLook[] _known = new LearnPaint.MoveLook[4];
    private readonly Rectangle[] _areas = new Rectangle[Things];
    private readonly float[] _hover = new float[Things];
    private LearnPaint.MoveLook _new;
    private PokemonAnimState _pose; // How it celebrates
    private string _place, _name, _level, _said;
    private bool _wasLeft;
    private float _shown, _look;
    private int _over = Nothing;

    // Which of the waiting moves this one is, how long it has been on the screen, what was picked for it and how long ago
    private int _turn, _turns, _age, _picked, _since;

    static MoveLearnUI()
    {
        // Don't run this on the server
        if (Main.dedServ) return;

        // The world waits while the player thinks (singleplayer only: other players can't be stopped)
        On_Main.CanPauseGame += static orig => orig() || (IsOpen && Main.netMode == NetmodeID.SinglePlayer);

        // The inventory's key leaves this screen instead
        On_Player.ToggleInv += static (orig, self) =>
        {
            if (IsOpen)
                UILoader.GetUIState<MoveLearnUI>().Leave();
            else
                orig(self);
        };
    }

    public override bool Visible => false; // Vanilla will update/draw this state through IngameFancyUI

    public static bool IsOpen => _pokemon != null && Main.inFancyUI && Main.InGameUI.CurrentState is MoveLearnUI;

    private static string Text(string key, params object[] args) => Language.GetTextValue("Mods.Pokerraria.MoveLearn." + key, args);

    public static string MoveName(MoveID move) => MoveTooltip.Name(move);

    public override int InsertionIndex(List<GameInterfaceLayer> layers) => layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));

    public override void Unload() => _told = default;

    // Opening and closing ---------------------------------------------------------------------------------------------

    /// <summary>
    ///     Opens the screen as soon as it's a good moment. Called every ten ticks while the move waits.
    /// </summary>
    internal static void Ask(PokemonData pokemon, MoveID move)
    {
        var player = Main.LocalPlayer;
        if (Busy(player))
        {
            _calm = 0;
            return;
        }

        // Opening the inventory is how the player says it's fine
        if (!Main.playerInventory && InDanger(player))
        {
            _calm = 0;
            if (_told == (pokemon, move))
                return;
            _told = (pokemon, move);
            Main.NewText(Text("Later", pokemon.DisplayName, MoveName(move)), new Color(120, 200, 255));
            return;
        }

        if (++_calm < 4)
            return;
        _calm = 0;
        Open(pokemon, move);
    }

    // Something else is on the screen
    private static bool Busy(Player player) =>
        Main.inFancyUI || Main.mapFullscreen || Main.ingameOptionsWindow || Main.drawingPlayerChat || Main.editSign || Main.editChest ||
        player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1 || player.tileEntityAnchor.InUse || PCInterface.Active ||
        !Main.mouseItem.IsAir || TooltipOverlay.GetHeldPokemon(out _) != null || Cutscenes.Playing || GymScenes.Playing;

    // Fighting, just hurt, or with someone near that wants to
    private static bool InDanger(Player player)
    {
        if (player.immuneTime > 0 || (player.itemAnimation > 0 && player.HeldItem.damage > 0))
            return true;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.boss)
                return true;
            if (npc.friendly || npc.damage <= 0 || npc.lifeMax <= 5 || npc.DistanceSQ(player.Center) > 640f * 640f)
                continue;
            if (npc.noTileCollide || Collision.CanHitLine(npc.position, npc.width, npc.height, player.position, player.width, player.height))
                return true;
        }

        return false;
    }

    public static void Open(PokemonData pokemon, MoveID move)
    {
        var screen = UILoader.GetUIState<MoveLearnUI>();
        _pokemon = pokemon;
        _inventoryOpen = Main.playerInventory;
        IngameFancyUI.OpenUIState(screen);
        UILinkPointNavigator.ChangePoint(TerramonPointID.LearnMove0);
        SoundEngine.PlaySound(in TerramonSoundID.DexOpen);
        screen.Arrive(move);
    }

    public static void Close()
    {
        var open = IsOpen;
        _pokemon = null;
        if (!open)
            return;
        HubUI.IngameFancyUIClose();
        Main.playerInventory = _inventoryOpen;
        Main.LocalPlayer.delayUseItem = true; // The click that closed it isn't for the item in hand
        UILinkPointNavigator.ChangePoint(GamepadPointID.Inventory0);
        SoundEngine.PlaySound(in TerramonSoundID.DexClose);
    }

    // The first of its moves to ask about
    internal void Arrive(MoveID move)
    {
        _shown = _turn = 0;
        _turns = Math.Max(1, _pokemon.PendingMoves.Count(one => !_pokemon.KnowsMove(one) && Pokerraria.DatabaseV2.GetMove(one) != null));
        _name = _pokemon.DisplayName;
        _level = Language.GetTextValue("Mods.Pokerraria.GUI.Party.LevelDisplay", _pokemon.Level);
        var home = DexEntry.Of(_pokemon.ID, PokedexEntryStatus.Seen, _pokemon.IsShiny);
        _place = home.Spots.Count > 0 ? home.Spots[0].Picture : home.Behind;
        _place ??= "Night";
        for (var i = 0; i < 4; i++)
            _known[i] = LookOf(_pokemon.Moves[i].ID, _pokemon.Moves[i]);
        Meet(move);
    }

    private void Meet(MoveID move)
    {
        _move = move;
        _new = LookOf(move, null);
        _pose = Pokerraria.DatabaseV2.GetMove(move)?.Category switch
        {
            MoveCategory.Physical => PokemonAnimState.Attack,
            MoveCategory.Special => PokemonAnimState.SpAttack,
            _ => PokemonAnimState.Status
        };
        _turn++;
        _age = _since = 0;
        _picked = _over = Nothing;
        _wasLeft = true;
        Array.Clear(_hover);
    }

    // The next move that waits, or the end
    private void GoOn()
    {
        var waiting = _pokemon.PendingMoves;
        waiting.RemoveAll(move => _pokemon.KnowsMove(move) || Pokerraria.DatabaseV2.GetMove(move) == null);
        if (waiting.Count > 0)
            Meet(waiting[0]);
        else
            Close();
    }

    private static LearnPaint.MoveLook LookOf(MoveID move, MoveData? known)
    {
        if (Pokerraria.DatabaseV2.GetMove(move) is not { } schema)
            return new LearnPaint.MoveLook { Name = "-", Color = new Color(74, 74, 88) };
        var attacks = schema.Category != MoveCategory.Status;
        var power = schema.Power is > 1 ? (int)schema.Power : 0;
        var accuracy = schema.Accuracy is > 0 and <= 100 ? (int)schema.Accuracy : 0;
        return new LearnPaint.MoveLook
        {
            Name = MoveName(move),
            Kind = $"{DexEntry.TypeName(schema.Type)}  ·  {Language.GetTextValue($"Mods.Pokerraria.Battle.MoveInfo.{schema.Category}")}",
            Stats = TestBattleUI.StatsOf(schema),
            Story = MoveTooltip.Description(move),
            Power = power > 0 ? power.ToString() : Text(attacks ? "Varies" : "NoDamage"),
            Accuracy = accuracy > 0 ? $"{accuracy}%" : Text("NeverMisses"),
            PowerValue = power,
            AccuracyValue = accuracy,
            PP = known?.PP ?? schema.PP,
            MaxPP = known is { } data ? PokemonData.MaxPPOf(data) : schema.PP,
            Emblem = ParticipantPanel.EmblemOf(schema.Type),
            Color = schema.Type.GetColor(),
            Same = attacks && _pokemon.Schema.Types.Contains(schema.Type)
        };
    }

    // What the player decides ------------------------------------------------------------------------------------------

    // It's done right away: what comes next is only for the eyes
    private void Forget(int slot)
    {
        var old = _pokemon.Moves[slot].ID;
        _pokemon.SetMove(slot, _move);
        _pokemon.PendingMoves.Remove(_move);
        Main.NewText(Text("Forgot", _name, MoveName(old), MoveName(_move)), new Color(50, 255, 130));
        _said = Text("Learned", _name, MoveName(_move));
        SoundEngine.PlaySound(in TerramonSoundID.BattleDecide);
        (_picked, _since) = (slot, ClientConfig.Instance.ReducedMotion ? LearnPaint.Learned - 1 : 0);
    }

    private void Decline()
    {
        _pokemon.PendingMoves.Remove(_move);
        _said = Text("DidNotLearn", _name, MoveName(_move));
        Main.NewText($"{_said} {Text("CanRelearn")}", Color.LightGray);
        SoundEngine.PlaySound(in TerramonSoundID.BattleCancel);
        (_picked, _since) = (Refuse, 0);
    }

    // The show goes to its end: first to the move learned, then out
    private void Hurry()
    {
        if (_picked == Refuse)
            _since = LearnPaint.Gone;
        else
            _since = _since < LearnPaint.Learned ? LearnPaint.Learned - 1 : LearnPaint.Over;
    }

    private void Leave()
    {
        if (_picked != Nothing)
            Hurry();
        else if (_age >= TooSoon)
            Decline();
    }

    // The mouse and the time ------------------------------------------------------------------------------------------

    public override void SafeUpdate(GameTime gameTime)
    {
        if (_pokemon == null)
            return;

        // With friends around the world doesn't wait. It's asked again later
        if (Main.LocalPlayer.dead || BattleClient.LocalBattleOngoing)
        {
            Close();
            return;
        }

        Recalculate(); // The size of the screen may have changed
        _shown = Math.Min(1f, _shown + 1f / 14f);
        _age++;
        if (_age == LearnPaint.Lands && _picked == Nothing)
            SoundEngine.PlaySound(TerramonSoundID.ShinySparkle with { Volume = 0.4f });
        if (_age == LearnPaint.Lands + 6 && _turn == 1)
            SoundEngine.PlaySound(_pokemon.GetCry());

        var mouse = BattleLook.Mouse;
        _look += (MathHelper.Clamp(mouse.X / Math.Max(1, BattleLook.Width) * 2f - 1f, -1f, 1f) - _look) * 0.08f;
        var over = _picked == Nothing ? Array.FindIndex(_areas, area => area.Contains((int)mouse.X, (int)mouse.Y)) : Nothing;
        if (over != _over && over != Nothing)
            SoundEngine.PlaySound(in TerramonSoundID.BattleSelect);
        _over = over;
        for (var i = 0; i < Things; i++)
            _hover[i] = i == over ? _hover[i] + (1f - _hover[i]) * 0.35f : _hover[i] < 0.02f ? 0f : _hover[i] * 0.72f;

        var left = Main.mouseLeft && Main.hasFocus;
        if (left && !_wasLeft)
        {
            if (_picked != Nothing)
                Hurry();
            else if (_age >= TooSoon && over == Refuse)
                Decline();
            else if (_age >= TooSoon && over != Nothing)
                Forget(over);
        }

        _wasLeft = left;
        for (var i = 0; i < Things; i++)
        {
            if (UILinkPointNavigator.Points.TryGetValue(TerramonPointID.LearnMove0 + i, out var link))
                link.Position = _areas[i].Center.ToVector2();
        }

        if (_picked != Nothing)
            PlayOut();
    }

    // 1, 2, and... poof!
    private void PlayOut()
    {
        _since++;
        if (_picked == Refuse)
        {
            if (_since >= LearnPaint.Gone)
                GoOn();
            return;
        }

        switch (_since)
        {
            case LearnPaint.One or LearnPaint.Two or LearnPaint.And:
                SoundEngine.PlaySound(TerramonSoundID.LearnCount with { Pitch = _since switch { LearnPaint.One => 0f, LearnPaint.Two => 0.167f, _ => 0.333f } });
                break;
            case LearnPaint.Poof:
                SoundEngine.PlaySound(in TerramonSoundID.LearnPoof);
                break;
            case LearnPaint.Learned:
                SoundEngine.PlaySound(in TerramonSoundID.LearnMove);
                break;
            case >= LearnPaint.Over:
                _known[_picked] = _new;
                GoOn();
                break;
        }
    }

    // Drawing ---------------------------------------------------------------------------------------------------------

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (_pokemon == null)
            return;
        DexPaint.Marks ??= ModContent.Request<Texture2D>("Pokerraria/Assets/GUI/Dex/Marks", AssetRequestMode.ImmediateLoad).Value;
        BattleLook.Paint(spriteBatch, Paint);
    }

    // Something that can be pointed at, from the top left of a canvas
    private void Touch(int id, Canvas c, int x, int y, int w, int h) => _areas[id] = new Rectangle(c.X + x * c.S, c.Y + y * c.S, w * c.S, h * c.S);

    private void Paint(SpriteBatch batch)
    {
        const int w = LearnPaint.Width, h = LearnPaint.Height;
        float time = BattleLook.Time, shown = P.OutCubic(_shown), since = _since;
        var s = BattleLook.Scale;

        // The night falls over the world behind it
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, BattleLook.Width, BattleLook.Height), new Rectangle(0, 0, 1, 1), new Color(7, 7, 22) * (0.66f * shown));

        // Under the player's hearts and mana, if they'd be in the way
        var tall = BattleLook.Height / s;
        var bars = Math.Max(8, (BattleLook.Width + w * s) / 2 > BattleLook.Width - 320f * Main.UIScale ? (int)(90f * Main.UIScale / s) : 0);
        var top = Math.Min(Math.Max(bars, (tall - h) / 2), tall - h - 6);
        var c = new Canvas(batch, (BattleLook.Width - w * s) / 2, (top + (int)((1f - shown) * 14f)) * s, s, shown);

        var learned = _picked is >= 0 and < Refuse;
        LearnPaint.Window(c, Text("Title"), time);
        if (_turns > 1)
            LearnPaint.Waiting(c.At(w - 12, 12), Text("Of", _turn, _turns), time);

        PaintPokemon(c.At(LearnPaint.SceneX, LearnPaint.SceneY), learned, time);

        // The new move. Its light leaves with its star
        var over = _picked == Nothing && _over is >= 0 and < Refuse ? _over : Nothing;
        var spent = _picked == Refuse ? since / LearnPaint.Gone : learned ? (since - LearnPaint.Falls) / 12f : 0f;
        LearnPaint.NewMove(c.At(LearnPaint.NewX, LearnPaint.NewY), _new, over == Nothing ? null : _known[over],
            new LearnPaint.Words(Text("New"), Text("SameType"), Text("Power"), Text("Accuracy")),
            MathHelper.Clamp((_age - LearnPaint.Lands) / 12f, 0f, 1f), MathHelper.Clamp(spent, 0f, 1f), time);

        // What's being asked, what would be lost, or what happened
        if (_picked != Nothing)
        {
            if (_picked == Refuse || since >= LearnPaint.Learned)
                LearnPaint.Heading(c, _said, 152.5f, 8f, _picked == Refuse ? P.LilacLight : P.GoldLight, _picked != Refuse, time);
        }
        else if (over != Nothing)
            LearnPaint.Loss(c, Text("ForgetThis", _known[over].Name), _known[over].Story, _known[over].Color);
        else
            LearnPaint.Heading(c, _over == Refuse ? Text("KeepThem") : Text("ForgetWhich", _name), 152.5f, 8f, P.Cream, false, time);

        for (var i = 0; i < 4; i++)
        {
            var at = LearnPaint.CardAt(i);
            Touch(i, c, at.X, at.Y, LearnPaint.CardWidth, LearnPaint.CardHeight);
            LearnPaint.Known(c, i, _known[i], _new, new P.ButtonLook { Hover = _hover[i], Shown = MathHelper.Clamp((_age - 6 - i * 4) / 14f, _turn > 1 ? 1f : 0f, 1f), Seed = i }, _picked, since, time);
        }

        PaintEnd(c, w);

        // Over everything: the stars that move
        BattleLook.Flush(batch);
        if (learned)
            LearnPaint.Count(c, _picked, [Text("One"), Text("Two"), Text("And"), Text("Poof")], since);
        BattleLook.Flush(batch);
        var far = new Vector2(w + 26, -54);
        if (_picked == Nothing)
        {
            LearnPaint.Comet(c, far, LearnPaint.NewHeart, 16f, _age / (float)LearnPaint.Lands, _new.Color);
            LearnPaint.Ring(c, LearnPaint.NewHeart, _age - LearnPaint.Lands, _new.Color);
        }
        else if (_picked == Refuse)
            LearnPaint.Comet(c, LearnPaint.NewHeart, far, -16f, since / LearnPaint.Gone * 1.2f, P.Mix(_new.Color, P.LilacLight, 0.6f));
        else
        {
            var home = LearnPaint.HeartOf(_picked);
            LearnPaint.Comet(c, LearnPaint.NewHeart, home, _picked % 2 == 0 ? 26f : -26f, (since - LearnPaint.Falls) / (LearnPaint.Learned - LearnPaint.Falls), _new.Color);
            LearnPaint.Ring(c, home, since - LearnPaint.Learned, _new.Color);
        }
    }

    // It under the stars of its moves
    private void PaintPokemon(Canvas c, bool learned, float time)
    {
        const int w = LearnPaint.SceneWidth, h = LearnPaint.SceneHeight;
        var arrived = MathHelper.Clamp((_turn > 1 ? 16 : _age) / 16f, 0f, 1f);
        DexPaint.Scene(c, w, h, DexPlaces.Of(_place), _look, arrived, time, (inside, iw, ih) =>
        {
            LearnPaint.Constellation(inside, [_known[0].Color, _known[1].Color, _known[2].Color, _known[3].Color], _new.Color, _over, learned ? _picked : Nothing, _since, arrived, time);
            var glad = learned && _since is >= LearnPaint.Learned and < LearnPaint.Learned + 44;
            DexPictures.Stand(inside, iw, ih, _pokemon.ID, _pokemon.IsShiny, glad ? _pose : PokemonAnimState.Idle, glad ? _since - LearnPaint.Learned : _age, glad, 30, Color.White * arrived);
        });
        DexPaint.Tag(c.At(7, h - 20), _name, 6f, P.Cream);
        DexPaint.Tag(c.At(w - 7, h - 20), _level, 5.4f, P.GoldLight, 1f);
    }

    private void PaintEnd(Canvas c, int w)
    {
        const int y = LearnPaint.Height - 24;
        var no = Text("DontLearn");
        var wide = S.SmallButtonWidth(no, c.S);
        var button = c.At(w - 12 - wide, y - (int)MathF.Round(_hover[Refuse])).Faded(_picked == Nothing ? 1f : 0.45f);
        Touch(Refuse, c, w - 12 - wide, y, wide, 18);
        S.SmallButton(button, wide, 18, no, P.Icon.Back, _hover[Refuse]);
        LearnPaint.Story(c, Text("CanRelearn"), 14, y + 6.4f, w - wide - 40, 5.2f, new Color(150, 158, 204), 1);
    }
}
