using Pokerraria.Content.Configs;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.LoveStory;
using Pokerraria.Content.NPCs;
using Pokerraria.Content.NPCs.Town;
using Pokerraria.Content.NPCs.Trainers;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders.UILoading;
using Pokerraria.ID;
using Pokerraria.Helpers;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.UI;
using Terraria.UI.Gamepad;

namespace Pokerraria.Content.GUI.Balloons;

/// <summary>
///     How the mod's characters speak: in a balloon that comes out of them (see <see cref="TalkPaint" />). The balloon
///     takes the place of Terraria's chat window when the player talks to one of them, with the same buttons, and short
///     ones come up by themselves: a greeting as someone passes by, a word at the start of a battle.
///     Only on the local player's screen: what's said is the same text the game already has.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class Talk : ModSystem
{
    /// <summary>
    ///     Something being said by someone.
    /// </summary>
    internal sealed class Speech
    {
        public NPC Who; // No one, for something that's written (see Read)
        public Vector2 Spot; // And where it's written
        public int Type;
        public string Name, Said, Text = string.Empty;
        public readonly List<(string Word, Color Color)> Marks = [];
        public Color Trim;
        public Texture2D Face;
        public bool Left, FaceFlip;
        public float Shown, Letters, Voice;
        public int Stays, Seed; // How long it stays once it's all said (only the short ones go by themselves)
        public int At, Of; // Which one of all there is to be told this is (see Numbered)

        // Where it is, in screen pixels, and how big, in art pixels
        public int X, Y, Width, Height;

        public bool Finished => Letters >= Text.Length;

        /// <summary>
        ///     Where the tail of the balloon ends: next to the head, on the side the balloon is on, without touching it.
        /// </summary>
        public Vector2 Tip => Who == null ? Spot : Who.Top + new Vector2((Left ? -1f : 1f) * (Who.width / 2f + 11f), Who.height * 0.08f + Who.gfxOffY);
    }

    internal sealed class Option
    {
        public string Label = string.Empty;
        public Color Color;
        public Action Does;
        public float Hover, Press, Shown;
        public Rectangle Area; // In screen pixels
    }

    private const float LettersPerTick = 1.15f;

    // How long someone waits before greeting the same player again (ticks)
    private const int GreetAgain = 60 * 150;

    internal static Speech Current;
    internal static readonly List<Option> Options = [];
    internal static readonly List<Speech> Barks = [];

    private static readonly Dictionary<int, Texture2D> Faces = [];
    private static readonly Dictionary<int, int> Greeted = [];
    private static int _age, _seeds;
    private static float _close; // How much the camera is with them, 0 to 1
    private static Vector2 _towards;

    /// <summary>
    ///     How high each one's voice is.
    /// </summary>
    private static readonly Dictionary<string, float> Voices = new()
    {
        ["ProfessorOak"] = -0.35f, ["NurseJoy"] = 0.5f, ["PokemartClerk"] = 0.05f, ["Brock"] = -0.3f, ["Misty"] = 0.4f, ["LtSurge"] = -0.4f, ["Erika"] = 0.35f, ["Koga"] = -0.2f, ["Sabrina"] = 0.15f,
        ["Blaine"] = -0.1f, ["Giovanni"] = -0.5f, ["Lorelei"] = 0.25f, ["Bruno"] = -0.55f, ["Agatha"] = 0f, ["Lance"] = -0.2f, ["Blue"] = 0.1f,
        ["Mica"] = 0.65f, ["Xisto"] = -0.55f
    };

    public override void Load() => On_Main.GUIChatDrawInner += InsteadOfTheWindow;

    public override void Unload()
    {
        Forget();
        var faces = Faces.Values.ToArray();
        Faces.Clear();
        Main.QueueMainThreadAction(() =>
        {
            foreach (var face in faces)
                face?.Dispose();
        });
    }

    public override void ClearWorld() => Forget();

    public override void OnWorldUnload() => Forget();

    private static void Forget()
    {
        Current = null;
        Options.Clear();
        Barks.Clear();
        Alerts.Clear();
        Greeted.Clear();
        _close = 0f;
    }

    /// <summary>
    ///     Whether the player is talking to one of the mod's characters, who speak in a balloon.
    /// </summary>
    private static bool TalkingToOurs(out NPC npc)
    {
        npc = Main.LocalPlayer.talkNPC >= 0 ? Main.npc[Main.LocalPlayer.talkNPC] : null;
        return ClientConfig.Instance.SpeechBalloons && npc is { active: true, ModNPC: { } ours } && ours.Mod == Pokerraria.Instance && !Main.editSign &&
               Main.InGameUI.CurrentState == null;
    }

    private static void InsteadOfTheWindow(On_Main.orig_GUIChatDrawInner orig, Main self)
    {
        if (!TalkingToOurs(out _))
            orig(self);
    }

    #region Short ones

    /// <summary>
    ///     Makes someone say one of their short lines (Barks.&lt;key&gt; in their texts), if they have it. With numbers at
    ///     the end (Hail1, Hail2...) one of them is picked.
    /// </summary>
    public static void Bark(NPC npc, string key, bool face, params object[] args)
    {
        if (Main.dedServ || npc?.ModNPC is not { } who)
            return;
        var path = who.GetLocalizationKey("Barks." + key);
        var count = 0;
        while (Language.Exists(path + (count + 1)))
            count++;
        if (count > 0)
            path += Main.rand.Next(1, count + 1);
        else if (!Language.Exists(path))
            return;
        Say(npc, Language.GetTextValue(path, args), face, 100);
    }

    /// <summary>
    ///     Makes someone say something in a balloon that goes away by itself.
    /// </summary>
    /// <param name="stays">How long it stays once it's all said (ticks).</param>
    public static void Say(NPC npc, string text, bool face, int stays)
    {
        if (Main.dedServ || !ClientConfig.Instance.SpeechBalloons || string.IsNullOrEmpty(text) || npc is not { active: true } || Main.LocalPlayer.DistanceSQ(npc.Center) > 1100f * 1100f ||
            Current?.Who == npc)
            return;
        Barks.RemoveAll(b => b.Who == npc);
        var speech = Begin(npc, face);
        speech.Stays = stays;
        Set(speech, text);
        Barks.Add(speech);
    }

    /// <summary>
    ///     Whether someone is still saying something in one of those balloons.
    /// </summary>
    internal static bool IsSaying(NPC npc) => Barks.Exists(b => b.Who == npc && b.Stays > 0);

    /// <summary>
    ///     What they're saying is taken as read.
    /// </summary>
    internal static void Hurry(NPC npc)
    {
        foreach (var bark in Barks)
        {
            if (bark.Who == npc)
                (bark.Letters, bark.Stays) = (bark.Text.Length, 0);
        }
    }

    // Those who just saw someone, and since when (ticks)
    internal static readonly List<(NPC Who, int Age)> Alerts = [];

    internal const int AlertLasts = 52;

    /// <summary>
    ///     An exclamation mark jumps out over someone who saw the player.
    /// </summary>
    internal static void Alert(NPC npc)
    {
        if (!Main.dedServ)
            Alerts.Add((npc, 0));
    }

    /// <summary>
    ///     Reads something that's written in the world: a balloon next to it that goes away by itself, or when the player
    ///     walks away.
    /// </summary>
    /// <param name="line">Which one of its <paramref name="lines" /> it is.</param>
    public static void Read(Vector2 at, string text, Color trim, int line = 0, int lines = 0)
    {
        if (Main.dedServ || string.IsNullOrEmpty(text))
            return;
        if (!ClientConfig.Instance.SpeechBalloons)
        {
            Main.NewText(text, trim);
            return;
        }

        Barks.RemoveAll(b => b.Who == null);
        var speech = new Speech { Spot = at, Trim = trim, Voice = -0.7f, Seed = ++_seeds % 9 + 1, Left = Main.LocalPlayer.Center.X > at.X, Stays = 60 * 5, At = line, Of = lines };
        Set(speech, text);
        Barks.Add(speech);
    }

    #endregion

    // What was said last by someone who has more to tell, and how much of it that makes
    private static (string Text, int At, int Of) _numbered;

    /// <summary>
    ///     For a line of a conversation that has more to it: the balloon shows how far along it is.
    /// </summary>
    /// <returns>The same text.</returns>
    public static string Numbered(string text, int at, int of)
    {
        _numbered = (text, at, of);
        return text;
    }

    private static Speech Begin(NPC npc, bool face)
    {
        var name = npc.ModNPC?.Name ?? string.Empty;
        return new Speech
        {
            Who = npc, Type = npc.type, Name = face ? npc.townNPC && npc.HasGivenName ? npc.GivenName : Lang.GetNPCNameValue(npc.type) : null, Trim = TrimOf(npc), Voice = Voices.GetValueOrDefault(name), Seed = ++_seeds % 9 + 1,
            Face = face ? FaceOf(npc) : null, FaceFlip = npc.spriteDirection == 1 != FacesRight(npc), Left = Main.LocalPlayer.Center.X > npc.Center.X
        };
    }

    private static void Set(Speech speech, string said)
    {
        speech.Said = said;
        speech.Letters = 0f;
        speech.Text = BattleScreenPaint.Untag(said, speech.Marks);
        if (!string.IsNullOrEmpty(Main.LocalPlayer.name))
            speech.Marks.Add((Main.LocalPlayer.name, BattlePaint.Gold));
    }

    private static bool FacesRight(NPC npc) => npc.ModNPC switch
    {
        TrainerNPC trainer => trainer.PictureFacesRight,
        NurseJoy => true,
        _ => false
    };

    /// <summary>
    ///     The color of someone's balloon: a trainer's is their Pokémon's.
    /// </summary>
    private static Color TrimOf(NPC npc) => npc.ModNPC switch
    {
        ProfessorOak => new Color(186, 214, 140),
        NurseJoy => new Color(255, 156, 186),
        PokemartClerk => new Color(110, 190, 255),
        TrainerNPC trainer => trainer.SignatureColor,
        _ => BattlePaint.Lilac
    };

    private static Texture2D FaceOf(NPC npc)
    {
        if (Faces.TryGetValue(npc.type, out var known))
            return known;
        Main.instance.LoadNPC(npc.type);
        if (TextureAssets.Npc[npc.type] is not { IsLoaded: true } sheet)
            return null;
        try
        {
            var texture = sheet.Value;
            var standing = new Rectangle(0, 0, texture.Width, texture.Height / Math.Max(1, Main.npcFrameCount[npc.type]));
            known = npc.ModNPC is TrainerNPC trainer ? TalkPaint.Face(texture, standing, trainer.FacePart) : TalkPaint.Face(texture, standing);
        }
        catch (Exception e)
        {
            // A sheet that can't be read back: the balloon goes without a face
            Pokerraria.Instance.Logger.Warn($"No face for {npc.ModNPC?.Name}", e);
        }

        return Faces[npc.type] = known;
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || Main.LocalPlayer is not { active: true } player)
            return;

        for (var i = Alerts.Count - 1; i >= 0; i--)
        {
            var (who, age) = Alerts[i];
            if (!who.active || age >= AlertLasts)
                Alerts.RemoveAt(i);
            else
                Alerts[i] = (who, age + 1);
        }

        for (var i = Barks.Count - 1; i >= 0; i--)
        {
            var bark = Barks[i];
            var over = bark.Who == null ? player.DistanceSQ(bark.Spot) > 320f * 320f : !bark.Who.active || bark.Who.type != bark.Type || bark.Who == Current?.Who;
            Speak(bark);
            if (bark.Finished)
                bark.Stays--;
            bark.Shown = over || bark.Stays <= 0 ? Math.Max(0f, bark.Shown - 1f / 9f) : Math.Min(1f, bark.Shown + 1f / 12f);
            if (bark.Shown <= 0f)
                Barks.RemoveAt(i);
        }

        // The camera comes a little closer to whoever the player is talking to
        var talking = Current != null && TalkingToOurs(out _) && !BattleClient.LocalBattleOngoing;
        if (talking)
            _towards = Vector2.Clamp(Current.Who.Center - player.Center, new Vector2(-260f, -120f), new Vector2(260f, 120f));
        _close = MathHelper.Clamp(_close + (talking && !ClientConfig.Instance.ReducedMotion ? 1f : -1f) / 34f, 0f, 1f);

        if (++_age % 30 == 0)
            Greet(player);
    }

    // Whoever the player walks up to says hello, once in a while
    private static void Greet(Player player)
    {
        if (player.dead || player.talkNPC >= 0 || BattleClient.LocalBattleOngoing || Cutscenes.Playing || Echoes.Playing || Barks.Count > 0)
            return;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not { } who || who.Mod != Pokerraria.Instance || !Voices.ContainsKey(who.Name) || Math.Abs(npc.Center.X - player.Center.X) > 16f * 15f ||
                Math.Abs(npc.Center.Y - player.Center.Y) > 16f * 6f || (Greeted.TryGetValue(npc.type, out var when) && _age - when < GreetAgain) || npc.ModNPC is TrainerNPC reserved && !reserved.Hails(player))
                continue;
            Greeted[npc.type] = _age;
            Bark(npc, who is TrainerNPC trainer ? trainer.HailFor(player) : "Hail", false, player.name);
            return;
        }
    }

    // A few more letters, with a little sound every few of them
    private static void Speak(Speech speech)
    {
        if (speech.Shown < 0.7f || speech.Finished)
            return;
        var before = (int)speech.Letters;
        speech.Letters += LettersPerTick;
        var now = Math.Min((int)speech.Letters, speech.Text.Length);
        if (now / 3 != before / 3 && now > 0 && char.IsLetterOrDigit(speech.Text[now - 1]) && !ClientConfig.Instance.ReducedAudio)
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f, Pitch = speech.Voice + Main.rand.NextFloat(-0.09f, 0.09f), MaxInstances = 4 });
    }

    #region The conversation

    /// <summary>
    ///     One tick of the conversation's balloon (called by <see cref="TalkUI" />).
    /// </summary>
    internal static void UpdateConversation(Vector2 mouse, bool click)
    {
        var wanted = TalkingToOurs(out var npc) && !string.IsNullOrEmpty(Main.npcChatText);
        if (wanted && (Current == null || Current.Who != npc))
        {
            Current = Begin(npc, true);
            Options.Clear();
        }

        if (Current == null)
            return;
        if (!wanted)
        {
            Current.Shown -= 1f / 8f;
            Options.Clear();
            if (Current.Shown <= 0f)
                Current = null;
            return;
        }

        if (Current.Said != Main.npcChatText)
        {
            Set(Current, Main.npcChatText);
            (Current.At, Current.Of) = _numbered.Text == Main.npcChatText ? (_numbered.At, _numbered.Of) : (0, 0);
            foreach (var option in Options)
                option.Shown = 0f;
        }

        Current.Shown = Math.Min(1f, Current.Shown + 1f / 13f);
        Speak(Current);
        FindOptions();

        var player = Main.LocalPlayer;
        var at = mouse.ToPoint();
        var over = Balloon(Current).Contains(at);
        foreach (var option in Options)
        {
            // They come in once everything is said, one after the other
            var ready = Current.Finished && (Options.IndexOf(option) is var i && (i == 0 || Options[i - 1].Shown > 0.35f));
            option.Shown = ready ? Math.Min(1f, option.Shown + 1f / 10f) : option.Shown;
            var on = option.Shown > 0.5f && option.Area.Contains(at);
            if (on && option.Hover < 0.05f)
                SoundEngine.PlaySound(in TerramonSoundID.BattleSelect);
            option.Hover = MathHelper.Clamp(option.Hover + (on ? 1f : -1f) / 7f, on ? 0.06f : 0f, 1f);
            option.Press = Math.Max(0f, option.Press - 1f / 8f);
            over |= on;
            if (!on || !click)
                continue;
            option.Press = 1f;
            Taken(player);
            SoundEngine.PlaySound(in TerramonSoundID.BattleDecide);
            option.Does();
            return;
        }

        if (!over)
            return;
        player.mouseInterface = true;
        if (!click)
            return;
        Taken(player);
        // A click on the balloon: all of it at once
        Current.Letters = Current.Text.Length;
    }

    private static void Taken(Player player)
    {
        player.mouseInterface = true;
        player.releaseUseItem = false;
        Main.mouseLeftRelease = false;
    }

    // The same buttons the window would have, from the same places
    private static void FindOptions()
    {
        string first = string.Empty, second = string.Empty;
        NPCLoader.SetChatButtons(ref first, ref second);
        var count = 0;

        void Offer(string label, Color color, Action does)
        {
            if (string.IsNullOrWhiteSpace(label))
                return;
            if (count == Options.Count)
                Options.Add(new Option());
            var option = Options[count++];
            (option.Label, option.Color, option.Does) = (label, color, does);
        }

        Offer(first, new Color(226, 62, 104), () => Press(true));
        Offer(second, new Color(58, 186, 144), () => Press(false));
        if (Current.Who.townNPC && !Main.remixWorld && Main.LocalPlayer.currentShoppingSettings.HappinessReport is { Length: > 0 } report)
        {
            Offer(Language.GetTextValue("UI.NPCCheckHappiness"), new Color(232, 156, 48), () =>
            {
                Main.npcChatCornerItem = 0;
                Main.npcChatText = report;
            });
        }

        Offer(Lang.inter[52].Value, new Color(98, 122, 226), Main.CloseNPCChatOrSign);
        if (Options.Count > count)
            Options.RemoveRange(count, Options.Count - count);
    }

    private static void Press(bool first)
    {
        if (NPCLoader.PreChatButtonClicked(first))
            NPCLoader.OnChatButtonClicked(first);
    }

    #endregion

    #region Where they go

    private static Rectangle Balloon(Speech speech) => new(speech.X, speech.Y - 6 * BattleLook.Scale, speech.Width * BattleLook.Scale, (speech.Height + 12) * BattleLook.Scale);

    /// <summary>
    ///     Puts a balloon next to whoever speaks, inside the screen. Returns its look right now.
    /// </summary>
    internal static TalkPaint.Look Place(Speech speech, bool options)
    {
        var s = BattleLook.Scale;
        (speech.Width, speech.Height) = TalkPaint.Measure(speech.Text, s, speech.Face != null ? 232 : 170);
        if (speech.Face != null)
            speech.Width = Math.Max(speech.Width, TalkPaint.WidthOfHead(speech.Name, speech.Face, s));
        var tip = Vector2.Transform(speech.Tip - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        var above = speech.Face != null ? TalkPaint.HeightOfHead(speech.Face) : 8;
        var below = options ? TalkPaint.OptionHeight + 16 : 8;
        speech.X = (int)MathHelper.Clamp(tip.X + (speech.Left ? -(speech.Width + 13) * s : 13 * s), 10 * s, Math.Max(10 * s, BattleLook.Width - (speech.Width + 10) * s));
        speech.Y = (int)MathHelper.Clamp(tip.Y - (speech.Height + 15) * s, (above + 6) * s, Math.Max((above + 6) * s, BattleLook.Height - (speech.Height + below) * s));
        return new TalkPaint.Look
        {
            Width = speech.Width, Height = speech.Height, Tip = (tip - new Vector2(speech.X, speech.Y)) / s, Left = speech.Left, Name = speech.Name, Text = speech.Text, Letters = (int)speech.Letters, Marks = speech.Marks,
            At = speech.At, Of = speech.Of, Trim = speech.Trim, Face = speech.Face, FaceFlip = speech.FaceFlip, Shown = MathHelper.Clamp(speech.Shown, 0f, 1f), Speaking = !speech.Finished, Waiting = options && speech.Finished, Seed = speech.Seed
        };
    }

    #endregion

    #region The camera

    public override void ModifyScreenPosition()
    {
        if (_close > 0f && !Main.gameMenu)
            Main.screenPosition += (_towards * 0.5f - new Vector2(0f, 26f)) * MathHelper.SmoothStep(0f, 1f, _close);
    }

    public override void ModifyTransformMatrix(ref Terraria.Graphics.SpriteViewMatrix transform)
    {
        if (_close > 0f && !Main.gameMenu)
            transform.Zoom *= 1f + 0.26f * MathHelper.SmoothStep(0f, 1f, _close);
    }

    #endregion
}

/// <summary>
///     Draws the balloons of <see cref="Talk" /> and takes the mouse for them.
/// </summary>
public sealed class TalkUI : SmartUIState
{
    private bool _wasDown;

    public override bool Visible => Talk.Current != null || Talk.Barks.Count > 0 || Talk.Alerts.Count > 0 || (Main.LocalPlayer.talkNPC >= 0 && !string.IsNullOrEmpty(Main.npcChatText));

    public override int InsertionIndex(List<GameInterfaceLayer> layers) => Math.Max(0, layers.FindIndex(layer => layer.Name.Equals("Vanilla: NPC / Sign Dialog")));

    public override void SafeUpdate(GameTime gameTime)
    {
        var click = Main.mouseLeft && !_wasDown;
        _wasDown = Main.mouseLeft;
        Talk.UpdateConversation(BattleLook.Mouse, click);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (Talk.Current == null && Talk.Barks.Count == 0 && Talk.Alerts.Count == 0)
            return;
        BattleLook.Paint(spriteBatch, DrawBalloons);
        if (Talk.Current == null)
            return;
        var mouse = BattleLook.Mouse.ToPoint();
        if (Talk.Options.Exists(o => o.Shown > 0.5f && o.Area.Contains(mouse)))
            Main.LocalPlayer.mouseInterface = true;
    }

    private static void DrawBalloons(SpriteBatch batch)
    {
        int s = BattleLook.Scale;
        var time = BattleLook.Time;
        foreach (var (who, age) in Talk.Alerts)
        {
            var at = Vector2.Transform(who.Top + new Vector2(0f, who.gfxOffY - 20f) - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            TalkPaint.Alert(new Canvas(batch, (int)MathF.Round(at.X), (int)MathF.Round(at.Y), s), age / (float)Talk.AlertLasts, time);
            BattleLook.Flush(batch);
        }

        foreach (var bark in Talk.Barks)
        {
            var look = Talk.Place(bark, false);
            TalkPaint.Balloon(new Canvas(batch, bark.X, bark.Y, s), look, time + bark.Seed);
            BattleLook.Flush(batch);
        }

        if (Talk.Current is not { } speech)
            return;
        var now = Talk.Place(speech, true);
        var c = new Canvas(batch, speech.X, speech.Y, s);
        TalkPaint.Balloon(c, now, time);
        // Clear of the balloon's tail, and all of them on the screen
        var all = -9;
        foreach (var option in Talk.Options)
            all += TalkPaint.OptionWidth(option.Label, s) + 9;
        var x = Math.Min(speech.Left ? 12 : 32, (BattleLook.Width - speech.X) / s - all - 10);
        for (var i = 0; i < Talk.Options.Count; i++)
        {
            var option = Talk.Options[i];
            var w = TalkPaint.OptionWidth(option.Label, s);
            option.Area = new Rectangle(speech.X + x * s, speech.Y + (speech.Height + 9) * s, w * s, TalkPaint.OptionHeight * s);
            if (option.Shown > 0f)
                TalkPaint.Option(c.At(x, speech.Height + 9), w, option.Label, new BattlePaint.ButtonLook { Color = option.Color, Hover = option.Hover, Press = option.Press, Shown = option.Shown, Seed = i * 13 }, time);
            x += w + 9;
            SetLink(i, option);
        }

        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsLeft = Talk.Options.Count > 0;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsMiddle = Talk.Options.Count > 1;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsRight = Talk.Options.Count > 2;
        UILinkPointNavigator.Shortcuts.NPCCHAT_ButtonsRight2 = Talk.Options.Count > 3;
    }

    // A gamepad goes from one option to the next with the game's own points
    private static void SetLink(int index, Talk.Option option)
    {
        if (index < 4)
            UILinkPointNavigator.SetPosition(2500 + index, option.Area.Center.ToVector2() / Main.UIScale);
    }
}
