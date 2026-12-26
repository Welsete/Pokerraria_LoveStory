using EasyPacketsLib;
using ReLogic.Content;
using Pokerraria.Content.Configs;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI;
using Pokerraria.Content.NPCs;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.Localization;

namespace Pokerraria.Content.Items.PokeBalls;

internal abstract class BasePkballProjectile : ModProjectile
{
    private const int MaxBounces = 5;

    private float _animSpeedMultiplier = 1;
    private int _bounces = MaxBounces;
    private PokemonNPC _capture;
    private float _catchRandom = -1;
    private float _glowStrength;
    private int _catchTries = 3;
    private bool _hasContainedLocal;
    private bool _hasReleasedLocal;
    private bool _isCaught;
    private float _rotation;
    private bool _rotationDirection;
    private Vector2 _wonAt; // Where it was when it flies back to whoever threw it
    private readonly Vector2[] _trail = new Vector2[9];
    private float _rotationVelocity;

    protected virtual int PokeballItem => ModContent.ItemType<BasePkballItem>();
    protected virtual float CatchModifier { get; private set; }

    /// <summary>
    ///     The color this ball glows while it holds a Pokémon (wobbling, clicking shut or bursting open), so the catch
    ///     can be followed in the dark.
    /// </summary>
    protected virtual Color GlowColor => Color.White;

    /// <summary>
    ///     The chance of this ball breaking when it hits nothing, 0 to 1. One that doesn't stays there to be picked up. The
    ///     better the ball, the harder it is to break.
    /// </summary>
    protected virtual float BreakChance => 0.5f;

    public override string Texture => "Pokerraria/Assets/Items/PokeBalls/" + GetType().Name;

    public override LocalizedText DisplayName =>
        Language.GetText($"Mods.Pokerraria.Items.{GetType().Name.Replace("Projectile", "Item")}.DisplayName");

    private ref float AITimer => ref Projectile.ai[0];

    private ref float AIState => ref Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 4;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.aiStyle = -1;
        Projectile.penetrate = -1;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var texture = TextureAssets.Projectile[Type].Value;

        var origin = new Vector2(texture.Width * 0.5f, 24 * 0.5f);
        var drawPos = Projectile.position - Main.screenPosition + origin + new Vector2(Projectile.gfxOffY) -
                      new Vector2(5, 5);
        var frame = new Rectangle(0, Projectile.frame * 24, 24, 24);
        var effects = Projectile.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // What it leaves behind on its way back
        if (AIState == (float)ActionState.Home && Projectile.alpha == 0)
        {
            for (var i = _trail.Length - 1; i >= 0; i--)
            {
                var left = 1f - (i + 1f) / (_trail.Length + 1f);
                Main.EntitySpriteDraw(texture, _trail[i] - Projectile.Size / 2f - Main.screenPosition + origin - new Vector2(5, 5), frame,
                    Color.Lerp(GlowColor, Color.White, 0.3f) with { A = 0 } * (left * left * 0.75f), Projectile.rotation, origin, Projectile.scale * (0.55f + 0.4f * left), effects);
            }
        }

        Main.EntitySpriteDraw(texture, drawPos, frame, Projectile.GetAlpha(lightColor), Projectile.rotation, origin,
            Projectile.scale, effects);

        if (_capture != null && Projectile.alpha == 0 && Main.mouseItem.IsAir && !Main.mouseText && !Main.inFancyUI &&
            !Main.LocalPlayer.cursorItemIconEnabled && !TooltipOverlay.IsHoldingPokemon())
        {
            var originOffsetDrawPos = drawPos - origin;
            var drawRect = new Rectangle((int)originOffsetDrawPos.X + 4, (int)originOffsetDrawPos.Y + 4, 16, 16);
            if (drawRect.Contains(Main.mouseX, Main.mouseY))
            {
                TooltipOverlay.DrawPokemonAtMouse(Main.spriteBatch, _capture.Data);
            }
        }

        return false;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_bounces > 0)
        {
            _bounces -= 1;
            SoundEngine.PlaySound(in TerramonSoundID.PkballBounce,
                Projectile.position);

            // If the projectile hits the left or right side of the tile, reverse the X velocity
            if (Math.Abs(Projectile.velocity.X - oldVelocity.X) > float.Epsilon) Projectile.velocity.X = -oldVelocity.X;

            // If the projectile hits the top or bottom side of the tile, reverse the Y velocity
            if (Math.Abs(Projectile.velocity.Y - oldVelocity.Y) > float.Epsilon) Projectile.velocity.Y = -oldVelocity.Y;

            Projectile.velocity.Y *= 0.7f;
            Projectile.velocity.X *= 0.55f;

            if (Projectile.velocity.Length() < 1.5f)
                _bounces = 0;
        }
        else
        {
            switch (AIState)
            {
                case (float)ActionState.Throw:
                    return true;
                case (float)ActionState.Catch when _bounces == 0:
                {
                    //caught = CatchPokemonChances(capture);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        //Generate new catch chance, (will switch pokeball to catching anim when value is recieved by clients)
                        _catchRandom = Main.rand.NextFloat(0, 1);
                        Projectile.netUpdate = true;
                    }

                    SoundEngine.PlaySound(in TerramonSoundID.PkballBounce,
                        Projectile.position);
                    _bounces = -1;
                    break;
                }
            }
        }

        return false;
    }

    public override bool? CanHitNPC(NPC target)
    {
        // A ball that just burst open stays a moment for its flash to fade: it can't catch anything anymore
        return target.ModNPC is PokemonNPC { PlasmaState: false } && _capture == null && !_hasReleasedLocal;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        var captureId = (byte)(_capture?.NPC.whoAmI ?? 255);
        writer.Write(captureId);
        writer.Write(_catchRandom);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        var captureId = reader.ReadByte();
        var catchRandomVar = reader.ReadSingle();

        if (_catchRandom == -1 && catchRandomVar != -1)
            _catchRandom = catchRandomVar;
        if (_capture == null && captureId != 255)
            _capture = Main.npc[captureId].ModNPC as PokemonNPC;
    }

    public override void OnSpawn(IEntitySource source)
    {
        Projectile.velocity += Main.player[Projectile.owner].velocity * 0.75f;
        if (Sandstorm.Happening && Main.player[Projectile.owner].ZoneDesert)
            Projectile.velocity.X -= 1.75f;
    }

    public override void OnKill(int timeLeft)
    {
        // Don't drop the item or spawn dusts if the projectile has already contained a Pokémon
        if (_hasContainedLocal) return;

        // Play a sound and spawn dusts when the projectile is destroyed
        SoundEngine.PlaySound(in SoundID.Dig, Projectile.position);
        for (var i = 0; i < 14; i++)
        {
            var d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                DustID.Marble);
            d.noGravity = true;
        }

        // Whoever threw it decides, and picks it up. In the shimmer it turned into another one
        if (Projectile.owner != Main.myPlayer || Projectile.shimmerWet)
            return;
        if (Main.rand.NextFloat() < BreakChance)
        {
            Break();
            CombatText.NewText(Projectile.getRect(), new Color(255, 130, 110), Language.GetTextValue("Mods.Pokerraria.Misc.BallBroke"));
            return;
        }

        var item = Item.NewItem(Projectile.GetSource_DropAsItem(), Projectile.getRect(), PokeballItem);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncItem, -1, -1, null, item, 1f);
    }

    // Its two halves come apart
    private void Break()
    {
        if (!Main.dedServ)
            Projectiles.PokeBallVisuals.Break(Projectile.Center, TextureAssets.Projectile[Type].Value, new Rectangle(0, Projectile.frame * 24, 24, 24), Projectile.velocity, Projectile.scale);
    }

    // On the court of a battle the land behind it doesn't stop the ball, but its floor does
    private bool _onCourt;

    private bool LandOnCourt()
    {
        if (!BattleCourt.Flat || Projectile.owner != Main.myPlayer)
        {
            if (_onCourt)
                Projectile.tileCollide = true;
            return _onCourt = false;
        }

        _onCourt = true;
        Projectile.tileCollide = false;
        if (Projectile.velocity.Y <= 0f || Projectile.Bottom.Y + Projectile.velocity.Y < BattleCourt.Level)
            return false;
        var before = Projectile.velocity;
        Projectile.position.Y = BattleCourt.Level - Projectile.height;
        Projectile.velocity.Y = 0f;
        return OnTileCollide(before);
    }

    public override void AI()
    {
        UpdateGlow();

        if (LandOnCourt())
        {
            Projectile.Kill();
            return;
        }

        // Fade out any applied light (and the burst's glow) before killing the projectile
        if (_hasReleasedLocal)
        {
            Projectile.light -= 0.025f;
            if (Projectile.light <= 0 && _glowStrength < 0.05f)
                Projectile.Kill();
            return;
        }

        if (Projectile.shimmerWet)
            ShimmerBehaviour();

        //if (AIState is > (float)ActionState.Throw and < (float)ActionState.CaptureComplete && Projectile.light < 0.35f)
        //    Projectile.light += 0.015f;

        if (GameplayConfig.Instance.FastAnimations)
            _animSpeedMultiplier = 0.7f;

        Projectile.damage = AIState == (float)ActionState.Throw ? 1 : 0;
        AITimer++;

        // Handle hitting the Pokémon on other clients
        if (!_hasContainedLocal && _capture != null)
            HitPkmn(_capture.NPC);

        // Calculate if the Pokémon is successfully caught
        if (_catchRandom > -1 && AIState == (float)ActionState.Catch)
        {
            _isCaught = CatchPokemonChances(_capture, _catchRandom);
            AITimer = 0;
            AIState = (float)ActionState.Capture;
        }

        switch (AIState)
        {
            case (float)ActionState.Throw:
            {
                Projectile.frame = (int)ActionState.Throw; //At state 1 should use throw sprite
                Projectile.rotation +=
                    Projectile.velocity.X *
                    0.05f; //Spin in air (feels better than static) based on current velocity so it slows down once it hits the ground
                if (AITimer >= 10f)
                    Projectile.velocity.Y += 0.25f; //(positive Y value makes projectile go down)

                // Sparkle particles
                if (Main.rand.NextBool((int)(10f * ((MaxBounces + 1 - _bounces) * 0.75f))))
                {
                    var dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height,
                        DustID.TreasureSparkle, -Projectile.velocity.X, -Projectile.velocity.Y);
                    dust.noGravity = true;
                    dust.velocity *= 0.75f;
                }

                break;
            }
            case (float)ActionState.Catch:
            {
                if (AITimer <
                    45 * _animSpeedMultiplier) //Stay still (no velocity) if 45 frames havent passed yet (60fps)
                {
                    Projectile.frame = (int)ActionState.Catch;
                    Projectile.rotation = _rotation;
                    Projectile.velocity.X = 0;
                    Projectile.velocity.Y = 0;
                }
                else
                {
                    Projectile.frame = (int)ActionState.Capture;
                    Projectile.rotation = 0;
                    Projectile.velocity.Y +=
                        0.25f; //Add to Y velocity so projectile moves downwards (i subtracted this in testing - the pokeball flew into the sky and disappeared)
                }

                break;
            }
            case (float)ActionState.Capture:
            {
                const float shakeIntensity = 0.15f;
                var shakeAtTick = 75 * _animSpeedMultiplier;
                Projectile.rotation += _rotationVelocity;
                if (AITimer >= shakeAtTick)
                {
                    //Main.NewText(catchTries, Color.CornflowerBlue);
                    if (_catchTries == 0 || GameplayConfig.Instance.FastAnimations)
                    {
                        if (_isCaught)
                        {
                            Projectile.frame = (int)ActionState.CaptureComplete;
                            SoundEngine.PlaySound(in TerramonSoundID.CatchClick,
                                Projectile.position);
                            ScreenWarp.Wave(Projectile.Center, 0.3f);
                            AIState = (float)ActionState.CaptureComplete;
                            AITimer = 0;
                        }
                        else
                        {
                            ReleasePokemon();
                            Projectile.alpha = 255;
                        }
                    }
                    else
                    {
                        _catchTries -= 1;
                        _rotationDirection = !_rotationDirection;
                        _rotationVelocity = _rotationDirection ? shakeIntensity : -shakeIntensity;
                        SoundEngine.PlaySound(TerramonSoundID.CatchWobble[2 - _catchTries],
                            Projectile.position);
                    }

                    AITimer = 0;
                    Projectile.rotation = 0;
                }
                else if (AITimer > shakeAtTick * 0.2 && _rotationVelocity != 0)
                {
                    _rotationVelocity = 0;
                    Projectile.rotation = 0;
                }
                else if (AITimer > shakeAtTick * 0.15 && _rotationVelocity != 0)
                {
                    _rotationVelocity = _rotationDirection ? shakeIntensity : -shakeIntensity;
                }
                else if (AITimer > shakeAtTick * 0.05 && _rotationVelocity != 0)
                {
                    _rotationVelocity = _rotationDirection ? -shakeIntensity : shakeIntensity;
                }

                break;
            }
            case (float)ActionState.CaptureComplete:
            {
                if (AITimer == 1)
                    for (var i = 0; i < 3; i++)
                        Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.YellowStarDust);
                if (AITimer < 46f * _animSpeedMultiplier)
                    break;
                AIState = (float)ActionState.Home;
                AITimer = 0;
                break;
            }
            case (float)ActionState.Home:
                FlyHome();
                break;
        }
    }

    /// <summary>
    ///     The ball goes back to the hand of whoever threw it, leaving light behind. Everyone sees it, and it's theirs once
    ///     it gets there.
    /// </summary>
    private void FlyHome()
    {
        var owner = Main.player[Projectile.owner];
        var hand = owner.MountedCenter + new Vector2(owner.direction * 6f, 2f + owner.gfxOffY);
        if (AITimer <= 1)
        {
            _wonAt = Projectile.Center;
            Array.Fill(_trail, _wonAt);
            SoundEngine.PlaySound(SoundID.Item7 with { Pitch = 0.35f, Volume = 0.8f }, Projectile.position);
            ScreenWarp.Wave(_wonAt, 0.2f);
        }

        var far = Vector2.Distance(_wonAt, hand);
        var t = Math.Min(1f, AITimer / (MathHelper.Clamp(24f + far / 18f, 28f, 62f) * _animSpeedMultiplier));
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.frame = (int)ActionState.CaptureComplete;
        if (t < 1f)
        {
            // Up and over, slow to leave and fast to arrive
            var top = new Vector2(MathHelper.Lerp(_wonAt.X, hand.X, 0.4f), Math.Min(_wonAt.Y, hand.Y) - 56f - far * 0.16f);
            var u = MathF.Pow(t, 1.5f);
            for (var i = _trail.Length - 1; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            Projectile.Center = Vector2.Lerp(Vector2.Lerp(_wonAt, top, u), Vector2.Lerp(top, hand, u), u);
            Projectile.rotation += 0.32f * (hand.X >= _wonAt.X ? 1f : -1f);
            Projectile.scale = 1f - 0.35f * MathHelper.Clamp((t - 0.75f) * 4f, 0f, 1f);
            if (AITimer % 2 == 0)
            {
                var spark = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.TreasureSparkle, 0f, 0.4f);
                spark.noGravity = true;
                spark.velocity *= 0.3f;
            }

            return;
        }

        if (Projectile.alpha == 0)
        {
            Projectile.alpha = 255;
            SoundEngine.PlaySound(SoundID.Grab, hand);
            for (var i = 0; i < 14; i++)
            {
                var out_ = MathHelper.TwoPi * i / 14f;
                var spark = Dust.NewDustPerfect(hand, DustID.TreasureSparkle, out_.ToRotationVector2() * 2.6f);
                spark.noGravity = true;
            }
        }

        PokemonCatchSuccess();
    }

    /// <summary>
    ///     Fades the glow in while the ball holds a Pokémon and out once it's done, and lights up the area around it.
    ///     Runs on every client, like the wobbling it follows.
    /// </summary>
    private void UpdateGlow()
    {
        float target;
        if (_hasReleasedLocal)
            target = 0f;
        else
            target = AIState switch
            {
                (float)ActionState.Catch => 1f,
                (float)ActionState.Capture => 1f,
                (float)ActionState.CaptureComplete => 1f,
                (float)ActionState.Home => 1f - Projectile.alpha / 255f,
                _ => 0f
            };

        // Bursting open fades a bit slower, so the flash is seen
        _glowStrength += (target - _glowStrength) * (_hasReleasedLocal ? 0.08f : 0.15f);
        if (_glowStrength < 0.01f || Main.dedServ)
            return;

        // Lights up the area like a torch, tinted by the ball's color
        Lighting.AddLight(Projectile.Center, Vector3.Lerp(Vector3.One, GlowColor.ToVector3(), 0.5f) * _glowStrength);
    }

    private void ShimmerBehaviour()
    {
        if (Type != ModContent.ProjectileType<AetherBallProjectile>() && Projectile.owner == Main.myPlayer)
        {
            var shimmer = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.position,
                new Vector2(Projectile.velocity.X, Projectile.velocity.Y * -0.8f),
                ModContent.ProjectileType<AetherBallProjectile>(), 0, 0, Projectile.owner);
            if (Main.projectile[shimmer].ModProjectile is BasePkballProjectile shimmerProj)
                shimmerProj.CatchModifier = CatchModifier;
            Projectile.Kill();
        }
        else if (_bounces > 0 && Projectile.velocity.Y < 0)
        {
            Projectile.shimmerWet = false;
            Projectile.velocity.Y *= -0.8f;
            SoundEngine.PlaySound(in TerramonSoundID.PkballBounce,
                Projectile.position);
            _bounces -= 1;
        }
    }

    public override bool? CanCutTiles() => false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        HitPkmn(target);
    }

    protected virtual bool CatchPokemonChances(PokemonNPC target, float random)
    {
        CatchModifier = ChangeCatchModifier(target); //Change modifier (can take into account values like pokemon type)

        var catchChance =
            _capture.Data.Schema.CatchRate / 255f *
            0.85f; //would / 3 to match game but that would be too hard at full HP

        // Like the main games, weakened Pokémon are easier to catch: up to 3x at very low HP
        var data = _capture.Data;
        if (data.MaxHP > 0)
            catchChance *= (3f * data.MaxHP - 2f * data.HP) / data.MaxHP;

        // Status conditions help too
        catchChance *= data.Status switch
        {
            NonVolatileStatus.Slp or NonVolatileStatus.Frz => 2.5f,
            NonVolatileStatus.Par or NonVolatileStatus.Psn or NonVolatileStatus.Tox or NonVolatileStatus.Brn => 1.5f,
            _ => 1f
        };
        catchChance = Math.Min(catchChance, 1f);
        //Main.NewText($"chance {catchChance * catchModifier}, random {random}");
        if (_catchRandom < catchChance * CatchModifier)
            return true;

        var split = (1 - catchChance) /
                    4; //Determine amount of times pokeball will rock (based on closeness to successful catch)

        if (random < catchChance + split * 1)
            _catchTries = 3;
        else if (random < catchChance + split * 2)
            _catchTries = 2;
        else if (random < catchChance + split * 3)
            _catchTries = 1;
        else
            _catchTries = 0;

        return false;
    }

    protected virtual float ChangeCatchModifier(PokemonNPC target)
    {
        return CatchModifier;
    }

    private void PokemonCatchSuccess()
    {
        // Don't run this code on other clients
        if (Projectile.owner != Main.myPlayer) return;

        TerramonWorld.PlaySoundOverBGM(TerramonSoundID.PkballCatchPla);

        // Caught mid-battle: like in the main games, catching gives the same EXP and EVs as knocking it out
        // (and the level ups, new moves and evolutions that come with them, once the battle is over).
        // One that was already knocked out gave its EXP when it fainted
        var catcher = TerramonPlayer.LocalPlayer;
        var inBattle = _capture.BattleClient?.Foe == catcher || catcher.BattleClient?.Foe == _capture;
        if (inBattle && _capture.Data is { HP: > 0 })
            catcher.DefeatedPokemon(_capture.Data, true);

        // Caught mid-battle: the battle is over
        _capture.EndBattleForCapture();

        Projectile.Kill();
        var schema = _capture.Data.Schema;
        var ballName = GetType().Name.Split("Projectile")[0];
        _capture.Data.Ball = Enum.Parse<BallID>(ballName);
        var player = TerramonPlayer.LocalPlayer;
        // Caught while knocked out: it comes to in the ball with a sliver of HP
        if (_capture.Data.HP == 0)
            _capture.Data.HP = 1;
        var addSuccess = player.AddPartyPokemon(_capture.Data, out var justRegistered);
        if (addSuccess)
        {
            Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.CatchSuccess",
                schema.Types[0].GetHexColor(), _capture.DisplayName));
        }
        else
        {
            var box = player.TransferPokemonToPC(_capture.Data);

            if (box == null)
            {
                Main.NewText(Language.GetTextValue(
                    "Mods.Pokerraria.Misc.CatchSuccessPCNoRoom",
                    schema.Types[0].GetHexColor(),
                    _capture.DisplayName,
                    player.Player.name));
                return;
            }

            var hasCustomName = box.GivenName != null;
            var messageKey = hasCustomName
                ? "Mods.Pokerraria.Misc.CatchSuccessPCCustomBoxName"
                : "Mods.Pokerraria.Misc.CatchSuccessPC";

            var messageArgs = hasCustomName
                ? new object[]
                {
                    schema.Types[0].GetHexColor(),
                    _capture.DisplayName,
                    box.GivenName,
                    player.GetDefaultNameForPCBox(box),
                    player.Player.name
                }
                : new object[]
                {
                    schema.Types[0].GetHexColor(),
                    _capture.DisplayName,
                    player.GetDefaultNameForPCBox(box),
                    player.Player.name
                };

            Main.NewText(Language.GetTextValue(messageKey, messageArgs));
        }

        if (!justRegistered ||
            !ClientConfig.Instance.ShowPokedexRegistrationMessages) return;
        Main.NewText(Language.GetTextValue("Mods.Pokerraria.Misc.PokedexRegistered", _capture.DisplayName),
            new Color(159, 162, 173));
    }

    private void HitPkmn(NPC target)
    {
        _hasContainedLocal = true;
        _capture = target.Pokemon();

        // Play sound effect
        SoundEngine.PlaySound(in TerramonSoundID.PkmnRecall);
        ScreenWarp.Pull(target.Center, Math.Max(target.width, target.height) + 74f, 26, 1.5f);

        // Register as seen in the player's Pokedex
        var ownerPlayer = Main.player[Projectile.owner].Pokerraria();
        ownerPlayer.UpdatePokedex(_capture.ID, PokedexEntryStatus.Seen, shiny: _capture.Data?.IsShiny ?? false);

        AIState = (float)ActionState.Catch;
        AITimer = 0;
        if (!GameplayConfig.Instance.FastAnimations)
            _bounces = 5; //If fast animation disabled, reset bounces to 5 (so the animation isn't shorter if it's already hit the ground)
        else if (_bounces > 2)
            _bounces = 2;

        // Calculate rotation to face the target (Pokemon)
        _rotation = (target.Center - Projectile.Center).ToRotation();

        // Ensure the Pokeball sprite doesn't appear upside down or reversed
        if (Math.Abs(_rotation) > MathHelper.PiOver2)
        {
            _rotation = _rotation > 0 ? _rotation - MathHelper.Pi : _rotation + MathHelper.Pi;
            Projectile.spriteDirection = 1;
        }
        else
        {
            Projectile.spriteDirection = -1;
        }

        _capture.Encapsulate(Projectile.position); // Destroy Pokémon NPC

        // Queue resync for the proojectile in multiplayer
        Projectile.netUpdate = true;
    }

    private void ReleasePokemon()
    {
        if (_capture == null) return;
        SoundEngine.PlaySound(in TerramonSoundID.CatchFail, Projectile.position);
        ScreenWarp.Wave(Projectile.Center, 0.4f);

        // Burst open: a last bright flash that fades out, and nothing left of the ball
        _glowStrength = 1f;
        Break();

        // Broke free mid-battle: come back out and the foe gets a free turn, as throwing the ball used the player's turn
        if (_capture.BattleClient?.Foe is TerramonPlayer thrower)
        {
            switch (Main.netMode)
            {
                case NetmodeID.SinglePlayer:
                    _capture.BreakFree(Projectile.Center);
                    BattleManager.Instance.SkipTurn(thrower.BattleClient);
                    break;
                case NetmodeID.MultiplayerClient:
                    // The thrower decides the catch (it adds the Pokémon on a success), so the server follows its result.
                    // Everyone else just shows it coming back out; the server's sync confirms it
                    _capture.BreakFree(Projectile.Center);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Mod.SendPacket(new BallBreakFreeRpc((byte)_capture.NPC.whoAmI, Projectile.Center));
                        // Wait for the server to use up this turn before picking anything
                        var local = BattleClient.LocalClient;
                        if (thrower == TerramonPlayer.LocalPlayer && local.CurrentRequest == ShowdownRequest.Any)
                            local.CurrentRequest = ShowdownRequest.Wait;
                    }

                    break;
                // Server: wait for the thrower's BallBreakFreeRpc instead of deciding here
            }

            _capture = null;
            _hasReleasedLocal = true;
            return;
        }

        // Release (respawn) the Pokémon on the server. It will be synced to all clients.
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            var source = Entity.GetSource_FromThis("PokemonRelease");
            var newNPC =
                NPC.NewNPC(source, (int)Projectile.Center.X, (int)Projectile.Center.Y,
                    _capture.Type); // spawn a new NPC at the new position
            var newPoke = Main.npc[newNPC].Pokemon();
            newPoke.ComeOut(Projectile.Center);
            newPoke.Data = _capture.Data;
            newPoke.NPC.spriteDirection = _capture.NPC.spriteDirection;
            newPoke.NPC.FindFrame();
            if (newPoke.Data.HP == 0)
                newPoke.AfterFailedCatchWhileKnockedOut(Projectile.owner);
            else
                newPoke.AfterFailedCatch(Projectile.owner, _capture.BrokenOut + 1);
        }

        _capture = null;
        _hasReleasedLocal = true;
    }

    private enum ActionState
    {
        Throw,
        Catch,
        Capture,
        CaptureComplete,
        Home
    }
}
