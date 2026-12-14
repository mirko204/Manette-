namespace Manette8Bits;

/// <summary>
/// Réduit un axe 16 bits (-32768…32767) à 256 niveaux (-128…127).
/// Le niveau 0 correspond exactement à 0 : le centre reste neutre.
/// Les niveaux négatifs valent n × 256 (−128 → −32768) et les positifs n × 32767 / 127
/// (127 → 32767), si bien que l'amplitude complète est conservée dans les deux sens.
/// </summary>
public static class StickQuantizer
{
    public const int MinLevel = -128;
    public const int MaxLevel = 127;

    public static int Level(short value)
    {
        double scaled = value < 0 ? value / 256.0 : value * MaxLevel / 32767.0;
        int level = (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
        return Math.Clamp(level, MinLevel, MaxLevel);
    }

    public static short FromLevel(int level) =>
        level < 0
            ? (short)(level * 256)
            : (short)Math.Round(level * 32767.0 / MaxLevel, MidpointRounding.AwayFromZero);

    public static short To8Bit(short value) => FromLevel(Level(value));
}
