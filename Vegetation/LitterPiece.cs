using System.Numerics;

namespace Vegetation;

/// <summary>
/// A leaf or a twig lying on a patch, from <see cref="LitterScatter.Pieces"/>.
/// </summary>
/// <param name="Kind">Whether it is a leaf or a twig.</param>
/// <param name="Species">
/// Which of <see cref="LitterSettings.Species"/> it fell from, by its place in the list.
/// </param>
/// <param name="Position">
/// The middle of the piece, from its patch's middle in meters, on the line it rests along.
/// </param>
/// <param name="Heading">
/// The way its length runs along the ground, in radians about the up axis from X toward Z, from
/// zero up to a whole turn.
/// </param>
/// <param name="Pitch">
/// How far its length rises along its heading, in radians, from the ground's level, where it lies
/// across a blade or two or has one end raised on them.
/// </param>
/// <param name="Length">
/// How long it is in meters, a leaf from stalk to tip and a twig along its straight line.
/// </param>
/// <param name="Width">
/// How wide it is in meters, a leaf across its card and a twig across its thickest end.
/// </param>
/// <param name="Box">
/// Which of its set's leaf boxes a leaf is cut from, which a twig has no use for and keeps at zero.
/// </param>
/// <param name="Tint">
/// The multiplier of its picture's albedo in linear sRGB that brings the set's mean color to the
/// color it has in the season, as <see cref="GrassBlade.RootColor"/> does for a blade.
/// </param>
/// <param name="Bow">
/// How far a twig's middle stands above the straight line it was placed along, in meters, which
/// bends it up and never down into what holds it. A leaf has none.
/// </param>
/// <param name="Sweep">
/// How far a twig's middle stands to the side of that line, in meters, to either side, which bends
/// it along the ground. A leaf has none.
/// </param>
/// <param name="Support">What holds it up.</param>
/// <remarks>
/// A piece is a plank on a line in the vertical plane of its heading. The line leaves the
/// ground at <see cref="LitterScatter.Lie"/> at its lower end and passes over the body of every
/// blade under the piece, <see cref="Clearance"/> above the highest point of them, and is the
/// lowest such line within the tilt the settings allow, so a piece lies on the mat where the blades
/// lie flat. A blade taller than that tilt can lift a piece gives way, meaning the piece lies
/// through it, and the blade is not bent.
/// </remarks>
public readonly record struct LitterPiece(
    LitterKind Kind,
    int Species,
    Vector3 Position,
    float Heading,
    float Pitch,
    float Length,
    float Width,
    int Box,
    Vector3 Tint,
    float Bow,
    float Sweep,
    LitterSupport Support)
{
    /// <summary>
    /// The unit vector along its length, from its stalk toward its tip for a leaf, which rises
    /// by <see cref="Pitch"/>.
    /// </summary>
    public Vector3 Axis
    {
        get
        {
            var (sin, cos) = Exact.SinCos(Heading);
            var (pitchSin, pitchCos) = Exact.SinCos(Pitch);
            return new Vector3(cos * pitchCos, pitchSin, sin * pitchCos);
        }
    }

    /// <summary>The unit vector across it along the ground, to the left of its heading.</summary>
    public Vector3 Side
    {
        get
        {
            var (sin, cos) = Exact.SinCos(Heading);
            return new Vector3(-sin, 0f, cos);
        }
    }

    /// <summary>
    /// The unit vector a leaf's card faces up out of, which tilts from the up axis by
    /// <see cref="Tilt"/>.
    /// </summary>
    public Vector3 Normal
    {
        get
        {
            var (sin, cos) = Exact.SinCos(Heading);
            var (pitchSin, pitchCos) = Exact.SinCos(Pitch);
            return new Vector3(-cos * pitchSin, pitchCos, -sin * pitchSin);
        }
    }

    /// <summary>
    /// How far it leans from level, in radians, from zero up to the settings' tilt.
    /// </summary>
    public float Tilt => MathF.Abs(Pitch);

    /// <summary>
    /// How far its underside stands above what holds it, in meters, a leaf's
    /// <see cref="LitterScatter.Lie"/> and a twig's added to its radius.
    /// </summary>
    public float Clearance => Kind == LitterKind.Leaf ? LitterScatter.Lie : LitterScatter.Lie + 0.5f * Width;
}
