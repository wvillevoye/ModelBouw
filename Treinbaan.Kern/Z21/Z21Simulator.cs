using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Treinbaan.Baan;

namespace Treinbaan.Z21;

/// <summary>Nagebootste Z21 op deze computer. Spreekt hetzelfde UDP-protocol als de echte.</summary>
public sealed class Z21Simulator : IDisposable
{
    public sealed class LocStaat { public int Stap; public bool Vooruit = true; public uint Functies; }

    private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<IPEndPoint, byte> _clients = new();
    private readonly ConcurrentDictionary<int, LocStaat> _locs = new();
    private readonly ConcurrentDictionary<int, int> _wissels = new();
    private readonly byte[] _melders = new byte[10];
    private volatile bool _spanning = true, _noodstop;

    public int Poort => ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;

    /// <param name="demo">Voor de demo: begin met alle wissels rechtdoor, de overweg open en het licht uit.</param>
    public Z21Simulator(Instellingen? demo = null)
    {
        // Stand 1 of 2 zoals op het netwerk; adressen tellen daar vanaf 0.
        foreach (var w in demo?.Wissels ?? []) _wissels[w.Adres - 1] = w.Omgekeerd ? 1 : 2;
        foreach (var s in demo?.Schakelaars ?? []) _wissels[s.Adres - 1] = s.Omgekeerd ? 2 : 1;
        _ = Task.Run(Luister);
    }

    private async Task Luister()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await _udp.ReceiveAsync(_stop.Token); }
                catch (SocketException) { continue; } // client is net verdwenen
                foreach (var b in Z21Protocol.Splits(r.Buffer)) await Verwerk(b, r.RemoteEndPoint);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    private async Task Verwerk(byte[] b, IPEndPoint van)
    {
        switch (b[2])
        {
            case 0x30: _clients.TryRemove(van, out _); return;
            case 0x50: _clients[van] = 1; return;
            case 0x85: await _udp.SendAsync(Status(), van); return;
            case 0x81: await _udp.SendAsync(Z21Protocol.Melders(b[4], b[4] == 0 ? _melders : new byte[10]), van); return;
            case 0x40 when Z21Protocol.XorKlopt(b): break;
            default: return;
        }
        switch (b[4])
        {
            case 0x21:
                _spanning = b[5] == 0x81;
                if (_spanning) _noodstop = false;
                await Meld(Z21Protocol.X(0x61, _spanning ? (byte)1 : (byte)0));
                break;
            case 0x80:
                _noodstop = true;
                foreach (var (adres, l) in _locs) { l.Stap = 0; await Meld(Info(adres, l)); }
                await Meld(Z21Protocol.X(0x81, 0));
                break;
            case 0xE3:
                var gevraagd = Adres(b);
                await _udp.SendAsync(Info(gevraagd, Loc(gevraagd)), van);
                break;
            case 0xE4:
                var a = Adres(b);
                var loc = Loc(a);
                if (b[5] == 0x13)
                {
                    var v = b[8] & 0x7F;
                    loc.Stap = v <= 1 ? 0 : v - 1;
                    loc.Vooruit = (b[8] & 0x80) != 0;
                    if (loc.Stap > 0) _noodstop = false;
                }
                else if (b[5] == 0xF8)
                {
                    var bit = 1u << (b[8] & 0x3F);
                    loc.Functies = (b[8] >> 6) switch { 1 => loc.Functies | bit, 0 => loc.Functies & ~bit, _ => loc.Functies ^ bit };
                }
                await Meld(Info(a, loc));
                break;
            case 0x43:
                await _udp.SendAsync(Wissel(b[5] << 8 | b[6]), van);
                break;
            case 0x53:
                var w = b[5] << 8 | b[6];
                if ((b[7] & 8) == 0) break;
                _wissels[w] = (b[7] & 1) + 1;
                await Meld(Wissel(w));
                break;
        }
    }

    private static int Adres(byte[] b) => (b[6] & 0x3F) << 8 | b[7];
    private LocStaat Loc(int adres) => _locs.GetOrAdd(adres, _ => new LocStaat());
    private byte[] Wissel(int w) => Z21Protocol.X(0x43, (byte)(w >> 8), (byte)w, (byte)_wissels.GetValueOrDefault(w));

    private static byte[] Info(int adres, LocStaat l)
    {
        var v = (byte)((l.Stap == 0 ? 0 : l.Stap + 1) | (l.Vooruit ? 0x80 : 0));
        var f = l.Functies;
        return Z21Protocol.X(0xEF, Z21Protocol.LocHoog(adres), (byte)adres, 4, v,
            (byte)((f & 1) << 4 | (f >> 1 & 0x0F)), (byte)(f >> 5), (byte)(f >> 13), (byte)(f >> 21));
    }

    private byte[] Status()
    {
        var b = new byte[20];
        b[0] = 20; b[2] = 0x84;
        var rijdt = _spanning ? _locs.Values.Sum(l => l.Stap > 0 ? 180 + l.Stap * 2 : 0) + 40 : 0;
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(4), (short)rijdt);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(10), 31);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(12), 18000);
        b[16] = (byte)((_noodstop ? 1 : 0) | (_spanning ? 0 : 2));
        return b;
    }

    /// <summary>Een trein rijdt een baanvak op of af. Meldt alleen veranderingen, net als de echte.</summary>
    public async Task ZetBezet(int adres, bool bezet)
    {
        var (module, bit) = ((adres - 1) / 8, (byte)(1 << (adres - 1) % 8));
        if ((_melders[module] & bit) != 0 == bezet) return;
        _melders[module] ^= bit;
        try { await Meld(Z21Protocol.Melders(0, _melders)); }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { } // demo stopt net
    }

    private async Task Meld(byte[] b)
    {
        foreach (var c in _clients.Keys) await _udp.SendAsync(b, c);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _udp.Dispose();
    }
}
