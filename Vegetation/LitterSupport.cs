namespace Vegetation;

/// <summary>What holds a piece of litter up, as <see cref="LitterPiece.Support"/> says.</summary>
public enum LitterSupport
{
    /// <summary>
    /// The ground alone. The piece's lower end lies on it, level where no blade is under the
    /// piece.
    /// </summary>
    Ground,

    /// <summary>
    /// The top of at least one blade of the grass under the piece, which sets the piece's height
    /// and its tilt.
    /// </summary>
    Blades,
}
