using System.Buffers.Binary;

namespace Treinbaan.Z21;

public abstract record Z21Bericht;
public sealed record Railspanning(bool Aan, bool Kortsluiting = false) : Z21Bericht;
public sealed record Noodstop : Z21Bericht;
public sealed record LocInfo(int Adres, int Stap, bool Vooruit, uint Functies) : Z21Bericht;
/// <summary>Stand: 0 onbekend, 1 uitgang 1 (P=0), 2 uitgang 2 (P=1).</summary>
public sealed record WisselInfo(int Adres, int Stand) : Z21Bericht;
/// <summary>Stand van bezetmelders aan de R-Bus. Groep 0 = module 1 tot en met 10, groep 1 = 11 tot en met 20.</summary>
public sealed record MelderInfo(int Groep, byte[] Modules) : Z21Bericht;
public sealed record SysteemStatus(int StroomMa, int Temperatuur, int VoedingMv, bool Noodstop, bool SpanningUit, bool Kortsluiting) : Z21Bericht;

/// <summary>
/// Berichten volgens "Z21 LAN Protocol Specification" (z21.eu), versie 1.13.
/// Elk bericht: lengte (2 bytes, little endian), header (2 bytes), data.
/// </summary>
public static class Z21Protocol
{
    public const int MaxStap = 126;

    public static byte[] Afmelden() => [0x04, 0, 0x30, 0];
    public static byte[] VraagStatus() => [0x04, 0, 0x85, 0];
    /// <summary>0x001 = rijden, schakelen en spanning; 0x002 = bezetmelders op de R-Bus; 0x100 = systeemstatus.</summary>
    public static byte[] ZetMeldingen() => [0x08, 0, 0x50, 0, 0x03, 0x01, 0, 0];
    public static byte[] VraagMelders(int groep) => [0x05, 0, 0x81, 0, (byte)groep];
    public static byte[] Melders(int groep, ReadOnlySpan<byte> modules) => [0x0F, 0, 0x80, 0, (byte)groep, .. modules];
    public static byte[] ZetSpanning(bool aan) => X(0x21, aan ? (byte)0x81 : (byte)0x80);
    public static byte[] StopAlles() => X(0x80);
    public static byte[] VraagLoc(int adres) => X(0xE3, 0xF0, LocHoog(adres), (byte)adres);

    public static byte[] ZetRijden(int adres, int stap, bool vooruit)
    {
        stap = Math.Clamp(stap, 0, MaxStap);
        // 0 = stop, 1 = noodstop, 2..127 = stap 1..126
        var v = (byte)(stap == 0 ? 0 : stap + 1);
        return X(0xE4, 0x13, LocHoog(adres), (byte)adres, (byte)(v | (vooruit ? 0x80 : 0)));
    }

    public static byte[] ZetFunctie(int adres, int functie, bool aan) =>
        X(0xE4, 0xF8, LocHoog(adres), (byte)adres, (byte)((aan ? 0x40 : 0) | (functie & 0x3F)));

    // Op het netwerk tellen wissels vanaf 0, in de app vanaf 1.
    public static byte[] VraagWissel(int adres) => X(0x43, (byte)((adres - 1) >> 8), (byte)(adres - 1));

    public static byte[] ZetWissel(int adres, bool uitgang2, bool activeer) =>
        X(0x53, (byte)((adres - 1) >> 8), (byte)(adres - 1), (byte)(0xA0 | (activeer ? 0x08 : 0) | (uitgang2 ? 1 : 0)));

    public static byte[] X(params ReadOnlySpan<byte> data)
    {
        var b = new byte[data.Length + 5];
        BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)b.Length);
        b[2] = 0x40;
        data.CopyTo(b.AsSpan(4));
        byte xor = 0;
        foreach (var d in data) xor ^= d;
        b[^1] = xor;
        return b;
    }

    /// <summary>Splitst een UDP-pakket; er kunnen meerdere berichten in zitten.</summary>
    public static IEnumerable<byte[]> Splits(byte[] pakket)
    {
        var i = 0;
        while (i + 4 <= pakket.Length)
        {
            var lengte = BinaryPrimitives.ReadUInt16LittleEndian(pakket.AsSpan(i));
            if (lengte < 4 || i + lengte > pakket.Length) yield break;
            yield return pakket[i..(i + lengte)];
            i += lengte;
        }
    }

    public static bool XorKlopt(byte[] b)
    {
        byte xor = 0;
        for (var i = 4; i < b.Length; i++) xor ^= b[i];
        return b.Length > 5 && xor == 0;
    }

    public static Z21Bericht? Lees(byte[] b)
    {
        if (b[2] == 0x84 && b.Length >= 20)
        {
            var d = b.AsSpan(4);
            var s = d[12];
            return new SysteemStatus(BinaryPrimitives.ReadInt16LittleEndian(d), BinaryPrimitives.ReadInt16LittleEndian(d[6..]),
                BinaryPrimitives.ReadUInt16LittleEndian(d[8..]), (s & 1) != 0, (s & 2) != 0, (s & 4) != 0);
        }
        if (b[2] == 0x80 && b.Length == 15) return new MelderInfo(b[4], b[5..]);
        if (b[2] != 0x40 || !XorKlopt(b)) return null;
        return b[4] switch
        {
            0x61 when b[5] == 0x00 => new Railspanning(false),
            0x61 when b[5] == 0x01 => new Railspanning(true),
            0x61 when b[5] == 0x08 => new Railspanning(false, true),
            0x81 => new Noodstop(),
            0x43 when b.Length == 9 => new WisselInfo((b[5] << 8 | b[6]) + 1, b[7] & 3),
            0xEF when b.Length >= 14 => LeesLoc(b),
            _ => null
        };
    }

    private static LocInfo LeesLoc(byte[] b)
    {
        var adres = (b[5] & 0x3F) << 8 | b[6];
        var v = b[8] & 0x7F;
        // Andere regelaars kunnen met 14 of 28 stappen rijden; reken om naar 126.
        var stap = (b[7] & 7) switch
        {
            4 => v <= 1 ? 0 : v - 1,
            2 => Stap28(v) * MaxStap / 28,
            _ => (v & 0x0F) <= 1 ? 0 : ((v & 0x0F) - 1) * MaxStap / 14
        };
        uint f = (uint)((b[9] >> 4 & 1) | (b[9] & 0x0F) << 1);
        for (var i = 10; i < b.Length - 1 && i < 13; i++) f |= (uint)b[i] << (5 + 8 * (i - 10));
        return new LocInfo(adres, stap, (b[8] & 0x80) != 0, f);
    }

    private static int Stap28(int v)
    {
        var s = (v & 0x0F) * 2 + (v >> 4 & 1);
        return s <= 3 ? 0 : s - 3;
    }

    public static byte LocHoog(int adres) => (byte)((adres >> 8) | (adres >= 128 ? 0xC0 : 0));
}
