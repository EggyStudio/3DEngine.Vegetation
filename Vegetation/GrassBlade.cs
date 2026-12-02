using System.Numerics;

namespace Vegetation;

/// <summary>
/// A blade of grass, a strip of nearly one width that narrows to a point over the last fifth of
/// its length along a curve, from <see cref="GrassBlades.Of"/>.
/// </summary>
/// <param name="Root">
/// The middle of its foot on the ground, at y 0, from its patch's middle, in meters.
/// </param>
/// <param name="Facing">
/// The way it leans, in radians about the up axis from X toward Z, from zero up to a whole turn.
/// </param>
/// <param name="Height">
/// How long it is along its curve, in meters, which is also as high as it can stand.
/// </param>
/// <param name="Width">
/// How wide it is over most of its length, in meters, from two and a half to nine millimeters
/// by its kind and its layer.
/// </param>
/// <param name="Lean">How far it leans from the up axis at its root, in radians.</param>
/// <param name="Curl">
/// How much further it bends over toward its facing from root to tip, in radians, so its tip leans
/// by <paramref name="Lean"/> and <paramref name="Curl"/> together, past a right angle where it
/// arches over and its tip points down.
/// </param>
/// <param name="Segments">
/// How many segments it is cut into along its curve at the most, from three to five, or three
/// for a fine blade.
/// </param>
/// <param name="Look">
/// Which of <see cref="GrassBlades.Looks"/> its picture is cut from, of three kinds of green
/// blade.
/// </param>
/// <param name="Dry">
/// Whether it is a dry, yellowed blade, which takes the settings' dry color.
/// </param>
/// <param name="Fine">
/// Whether it is of the short fine layer under the longer coarse tufts, which closes the
/// ground.
/// </param>
/// <param name="RootColor">
/// The tint of its picture at the root, a multiplier of the albedo in linear sRGB, which brings the
/// picture's mean to the settings' root color strayed by the seed.
/// </param>
/// <param name="TipColor">
/// The tint of its picture at the tip, as above for the settings' tip color.
/// </param>
/// <remarks>
/// The curve is a quadratic Bezier in the plane of its facing, whose first half leaves the root at
/// <paramref name="Lean"/> and whose second half arrives at the tip at <paramref name="Lean"/> plus
/// <paramref name="Curl"/>, the two arms of its control polygon half the blade's height each, so
/// the curve is the same however many segments it is cut into and a far patch's coarser blade is
/// the same blade.
/// </remarks>
public readonly record struct GrassBlade(
    Vector3 Root,
    float Facing,
    float Height,
    float Width,
    float Lean,
    float Curl,
    int Segments,
    int Look,
    bool Dry,
    bool Fine,
    Vector3 RootColor,
    Vector3 TipColor)
{
    /// <summary>
    /// How high its tip stands above the ground, in meters, which is under half of
    /// <see cref="Height"/> where it has drooped.
    /// </summary>
    public float TipHeight => Root.Y + 0.5f * Height * (MathF.Cos(Lean) + MathF.Cos(Lean + Curl));

    /// <summary>
    /// The highest point of its curve, from its patch's middle in meters, which is its tip where
    /// the blade still rises there and a point along it where it has arched over.
    /// </summary>
    /// <remarks>
    /// A fallen leaf rests on the blade's body, which <see cref="At"/> gives, and this is the
    /// highest point of it.
    /// </remarks>
    public Vector3 Top
    {
        get
        {
            var (_, leanCos) = Exact.SinCos(Lean);
            var (_, tipCos) = Exact.SinCos(Lean + Curl);
            var half = 0.5f * Height;
            var (firstY, lastY) = (half * leanCos, half * leanCos + half * tipCos);
            // The curve's height has its one turning point at the root's arm over twice that arm
            // less the tip's, inside the curve only where the second arm points down.
            return At(lastY >= firstY ? 1f : firstY <= 0f ? 0f : firstY / (2f * firstY - lastY));
        }
    }

    /// <summary>A point along its curve, from its patch's middle in meters.</summary>
    /// <param name="t">How far along it, from 0 at the root to 1 at the tip.</param>
    /// <returns>
    /// The point of the blade's centerline, the same curve its mesh is swept along, and the one
    /// <see cref="LitterScatter"/> reads for a leaf to rest on.
    /// </returns>
    public Vector3 At(float t)
    {
        var (sin, cos) = Exact.SinCos(Facing);
        var (leanSin, leanCos) = Exact.SinCos(Lean);
        var (tipSin, tipCos) = Exact.SinCos(Lean + Curl);
        var half = 0.5f * Height;
        var (firstX, firstY) = (half * leanSin, half * leanCos);
        var (lastX, lastY) = (firstX + half * tipSin, firstY + half * tipCos);
        var u = 1f - t;
        var across = 2f * u * t * firstX + t * t * lastX;
        var up = 2f * u * t * firstY + t * t * lastY;
        return new Vector3(Root.X + cos * across, Root.Y + up, Root.Z + sin * across);
    }
}
