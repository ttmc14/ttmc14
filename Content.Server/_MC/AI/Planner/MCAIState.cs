using System.Numerics;

namespace Content.Server._MC.AI.Planner;

/// <summary>
/// Stores up to 128 facts inline and supports larger custom domains.
/// </summary>
internal readonly record struct MCAIState(UInt128 Bits, BigInteger Overflow)
{
    /// <summary>
    /// Creates a mask for the fact at the given zero-based index.
    /// </summary>
    public static MCAIState Bit(int index)
    {
        return index < 128
            ? new MCAIState(UInt128.One << index, BigInteger.Zero)
            : new MCAIState(UInt128.Zero, BigInteger.One << (index - 128));
    }

    /// <summary>
    /// Counts the set facts in both parts of the mask.
    /// </summary>
    public int CountBits() =>
        (int) UInt128.PopCount(Bits) + (int) BigInteger.PopCount(Overflow);

    public static MCAIState operator &(MCAIState left, MCAIState right) =>
        new(left.Bits & right.Bits, left.Overflow & right.Overflow);

    public static MCAIState operator |(MCAIState left, MCAIState right) =>
        new(left.Bits | right.Bits, left.Overflow | right.Overflow);

    public static MCAIState operator ^(MCAIState left, MCAIState right) =>
        new(left.Bits ^ right.Bits, left.Overflow ^ right.Overflow);

    public static MCAIState operator ~(MCAIState value) => new(~value.Bits, ~value.Overflow);
}
