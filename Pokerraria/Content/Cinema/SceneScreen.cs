using Microsoft.Xna.Framework.Graphics;
using Pokerraria.Content.Depth;
using Pokerraria.Content.Effects;
using P = Pokerraria.Content.GUI.TurnBased.BattlePaint;

namespace Pokerraria.Content.Cinema;

/// <summary>
///     Turns what happens in a <see cref="GymShow" /> into the picture that is enlarged over the screen: its scenery as the
///     eye sees it, bent by the blows and turned into its negative for an instant by the biggest ones. Only a graphics
///     device: nothing here knows about the game.
/// </summary>
internal sealed class SceneScreen(GraphicsDevice device) : IDisposable
{
    private struct Ripple
    {
        public Vector3 At;
        public float Age, Length, Strength;
        public bool Heat;
    }

    private readonly List<Ripple> _ripples = [];
    private readonly Lens[] _lenses = new Lens[6];
    private RenderTarget2D _bent;
    private int _negative, _rested = 99;

    public void Dispose() => _bent?.Dispose();

    public void Clear()
    {
        _ripples.Clear();
        _negative = 0;
    }

    /// <summary>
    ///     How many of the screen's pixels each pixel of the picture takes.
    /// </summary>
    public static int Zoom(int height) => Math.Max(2, (int)MathF.Round(height / 540f));

    /// <summary>
    ///     One tick, after the show's own.
    /// </summary>
    public void Update(GymShow show)
    {
        _rested++;
        if (_negative > 0)
            _negative--;
        for (var i = _ripples.Count - 1; i >= 0; i--)
        {
            var one = _ripples[i];
            if (++one.Age >= one.Length)
                _ripples.RemoveAt(i);
            else
                _ripples[i] = one;
        }

        foreach (var cue in show.Cues)
        {
            switch (cue.Kind)
            {
                case CueKind.Wave or CueKind.Heat:
                    if (_ripples.Count == _lenses.Length)
                        _ripples.RemoveAt(0);
                    _ripples.Add(new Ripple { At = cue.At, Strength = cue.Strength, Heat = cue.Kind == CueKind.Heat, Length = cue.Kind == CueKind.Heat ? 50f : 34f + 18f * cue.Strength });
                    break;
                // Never twice in the same second
                case CueKind.Negative when _rested > 60:
                    (_negative, _rested) = (4, 0);
                    break;
            }
        }
    }

    /// <summary>
    ///     Draws the scene for a screen of this size. It leaves the device drawing on a picture of its own.
    /// </summary>
    public Texture2D Render(Diorama diorama, SpriteBatch batch, GymShow show, IActors actors, int width, int height, float time)
    {
        var zoom = Zoom(height);
        int w = (width + zoom - 1) / zoom, h = (height + zoom - 1) / zoom;
        var eye = show.Eye(w / (float)h);
        diorama.Begin(eye, w, h, new Color(6, 5, 14));
        show.Hall.Draw(diorama, actors, true);
        if (_ripples.Count == 0 && _negative == 0)
            return diorama.Picture;

        if (_bent == null || _bent.IsDisposed || _bent.Width != w || _bent.Height != h)
        {
            _bent?.Dispose();
            _bent = new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        device.SetRenderTarget(_bent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        batch.Draw(diorama.Picture, Vector2.Zero, Color.White);
        batch.End();
        var count = 0;
        foreach (var one in _ripples)
        {
            var at = eye.See(one.At);
            if (at.Z <= 0f)
                continue;
            var t = one.Age / one.Length;
            _lenses[count++] = one.Heat
                ? new Lens { Kind = Lens.Shape.Heat, At = Place(at), Reach = h * 0.7f, Push = h * 0.008f * one.Strength * MathF.Sin(t * MathF.PI) }
                : new Lens { Kind = Lens.Shape.Wave, At = Place(at), Reach = h * (0.5f + 0.55f * one.Strength) * P.OutCubic(t * 0.9f + 0.06f), Width = h * (0.1f + 0.05f * one.Strength), Push = h * (0.014f + 0.017f * one.Strength) * (1f - t) * (1f - t) };
        }

        if (count > 0)
            WarpPaint.Bend(device, diorama.Picture, _lenses.AsSpan(0, count), time, 0.35f);
        if (_negative > 0)
            WarpPaint.Negative(batch, P.Sheets.Pixel, w, h, 1);
        return _bent;

        Vector2 Place(Vector3 seen) => new((seen.X * 0.5f + 0.5f) * w, (seen.Y * 0.5f + 0.5f) * h);
    }
}
