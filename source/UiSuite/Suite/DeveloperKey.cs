using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace UiSuite;

/// <summary>
/// Xero's developer key (the one that unlocks Mod Tools; a copy of Mod Tools' check, kept the same): a small text file
/// issued by the mods' author, signed with their private key (ECDSA P-256, SHA-256). UI Suite holds only the public key
/// (DeveloperKeyTrust), so nobody else can make a key that works. Windows+ runs only with one until it is approved for
/// every player. The author's own key is also pinned by its fingerprint, so it keeps working whatever happens to the
/// signing key.
/// <para>The file:</para>
/// <code>
/// Xero Mod Tools developer key
/// id=3f9c0a1b2c3d4e5f
/// name=Someone
/// issued=2026-12-24
/// expires=never
/// owner=no
/// sig=(base64 of r||s, 64 bytes, over the lines above joined with \n)
/// </code>
/// <para>The signature is checked here with plain managed arithmetic (no platform crypto), so it works the same under
/// Wine / Proton. Only SHA-256 comes from the runtime.</para>
/// </summary>
internal static class DeveloperKey
{
    internal const string Header = "Xero Mod Tools developer key";

    internal readonly record struct Result(bool Valid, string Holder, string Id, bool Owner, string Expires, string Why);

    /// <summary>Checks a key file's text against the public key (hex of X||Y, 64 bytes), the owner's fingerprint (hex
    /// SHA-256 of the signed lines) and the revoked ids, on <paramref name="today"/> (UTC date).</summary>
    internal static Result Check(string text, string publicKeyHex, string ownerFingerprint, IReadOnlyCollection<string> revoked, DateTime today)
    {
        if (!TryParse(text, out var fields, out var payload, out var sig, out var why))
            return new Result(false, "", "", false, "", why);
        var id = fields.GetValueOrDefault("id", "");
        var name = fields.GetValueOrDefault("name", "");
        var expires = fields.GetValueOrDefault("expires", "never");
        var owner = fields.GetValueOrDefault("owner", "no") == "yes";
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        // The owner's key: its fingerprint is built in, so it always works.
        if (owner && ownerFingerprint.Length == 64 && fingerprint == ownerFingerprint.ToLowerInvariant())
            return new Result(true, name, id, true, expires, "the owner's key");
        if (id.Length == 0 || name.Length == 0)
            return new Result(false, name, id, owner, expires, "the key has no id or name");
        if (!VerifyP256(Encoding.UTF8.GetBytes(payload), sig, publicKeyHex))
            return new Result(false, name, id, owner, expires, "the key's signature doesn't match (not issued by Xero, or changed)");
        if (revoked.Contains(id))
            return new Result(false, name, id, owner, expires, "this key was withdrawn");
        if (expires != "never")
        {
            if (!DateTime.TryParseExact(expires, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var until))
                return new Result(false, name, id, owner, expires, "the key's end date can't be read");
            if (today.Date > until.Date)
                return new Result(false, name, id, owner, expires, $"the key ran out on {expires}");
        }
        return new Result(true, name, id, owner, expires, "signed by Xero");
    }

    /// <summary>The key's fields, the signed text (the lines before sig=, joined with \n) and the signature.</summary>
    internal static bool TryParse(string text, out Dictionary<string, string> fields, out string payload, out byte[] sig, out string why)
    {
        fields = new Dictionary<string, string>(StringComparer.Ordinal);
        payload = "";
        sig = Array.Empty<byte>();
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0)
        {
            why = "the key file is empty (keys are issued by Xero; an empty file no longer unlocks)";
            return false;
        }
        if (lines[0] != Header)
        {
            why = "this isn't a Mod Tools developer key";
            return false;
        }
        var signed = new List<string> { lines[0] };
        for (var i = 1; i < lines.Count; i++)
        {
            var eq = lines[i].IndexOf('=');
            if (eq <= 0)
            {
                why = "the key file is damaged";
                return false;
            }
            var k = lines[i][..eq];
            var v = lines[i][(eq + 1)..];
            if (k == "sig")
            {
                try { sig = Convert.FromBase64String(v); }
                catch (FormatException) { sig = Array.Empty<byte>(); }
                payload = string.Join("\n", signed);
                why = sig.Length == 64 ? "" : "the key's signature is damaged";
                return sig.Length == 64;
            }
            fields[k] = v;
            signed.Add(lines[i]);
        }
        why = "the key has no signature";
        return false;
    }

    // ---- ECDSA P-256 verification (FIPS 186-4), managed --------------------------------------------------------------

    private static readonly BigInteger P = Hex("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");
    private static readonly BigInteger A = P - 3;
    private static readonly BigInteger B = Hex("5AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B");
    private static readonly BigInteger N = Hex("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");
    private static readonly BigInteger Gx = Hex("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296");
    private static readonly BigInteger Gy = Hex("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5");

    private static BigInteger Hex(string h) => new(Convert.FromHexString(h), isUnsigned: true, isBigEndian: true);
    private static BigInteger Mod(BigInteger x, BigInteger m) { var r = x % m; return r.Sign < 0 ? r + m : r; }
    private static BigInteger Inv(BigInteger x, BigInteger m) => BigInteger.ModPow(Mod(x, m), m - 2, m);

    /// <summary>A point in Jacobian coordinates (X/Z², Y/Z³); Z = 0 is the point at infinity.</summary>
    private readonly record struct Pt(BigInteger X, BigInteger Y, BigInteger Z)
    {
        public bool Inf => Z.IsZero;
    }

    private static Pt Double(Pt p)
    {
        if (p.Inf || p.Y.IsZero)
            return new Pt(0, 1, 0);
        var yy = Mod(p.Y * p.Y, P);
        var s = Mod(4 * p.X * yy, P);
        var zz = Mod(p.Z * p.Z, P);
        var m = Mod(3 * p.X * p.X + A * zz * zz, P);
        var x = Mod(m * m - 2 * s, P);
        var y = Mod(m * (s - x) - 8 * yy * yy, P);
        var z = Mod(2 * p.Y * p.Z, P);
        return new Pt(x, y, z);
    }

    private static Pt Add(Pt p, Pt q)
    {
        if (p.Inf)
            return q;
        if (q.Inf)
            return p;
        var z1z1 = Mod(p.Z * p.Z, P);
        var z2z2 = Mod(q.Z * q.Z, P);
        var u1 = Mod(p.X * z2z2, P);
        var u2 = Mod(q.X * z1z1, P);
        var s1 = Mod(p.Y * q.Z * z2z2, P);
        var s2 = Mod(q.Y * p.Z * z1z1, P);
        if (u1 == u2)
            return s1 == s2 ? Double(p) : new Pt(0, 1, 0);
        var h = Mod(u2 - u1, P);
        var r = Mod(s2 - s1, P);
        var hh = Mod(h * h, P);
        var hhh = Mod(h * hh, P);
        var v = Mod(u1 * hh, P);
        var x = Mod(r * r - hhh - 2 * v, P);
        var y = Mod(r * (v - x) - s1 * hhh, P);
        var z = Mod(h * p.Z * q.Z, P);
        return new Pt(x, y, z);
    }

    private static Pt Mul(Pt p, BigInteger k)
    {
        var r = new Pt(0, 1, 0);
        var bits = k.ToByteArray(isUnsigned: true, isBigEndian: true);
        foreach (var b in bits)
            for (var i = 7; i >= 0; i--)
            {
                r = Double(r);
                if (((b >> i) & 1) != 0)
                    r = Add(r, p);
            }
        return r;
    }

    /// <summary>ECDSA P-256 with SHA-256: <paramref name="sig"/> is r||s (32 bytes each), the public key hex X||Y.</summary>
    internal static bool VerifyP256(byte[] message, byte[] sig, string publicKeyHex)
    {
        try
        {
            if (sig.Length != 64 || publicKeyHex.Length != 128)
                return false;
            var key = Convert.FromHexString(publicKeyHex);
            var qx = new BigInteger(key.AsSpan(0, 32), isUnsigned: true, isBigEndian: true);
            var qy = new BigInteger(key.AsSpan(32, 32), isUnsigned: true, isBigEndian: true);
            // The public key must be a point on the curve.
            if (qx >= P || qy >= P || Mod(qy * qy - (qx * qx * qx + A * qx + B), P) != 0)
                return false;
            var r = new BigInteger(sig.AsSpan(0, 32), isUnsigned: true, isBigEndian: true);
            var s = new BigInteger(sig.AsSpan(32, 32), isUnsigned: true, isBigEndian: true);
            if (r.Sign <= 0 || r >= N || s.Sign <= 0 || s >= N)
                return false;
            var e = new BigInteger(SHA256.HashData(message), isUnsigned: true, isBigEndian: true);
            var w = Inv(s, N);
            var u1 = Mod(e * w, N);
            var u2 = Mod(r * w, N);
            var pt = Add(Mul(new Pt(Gx, Gy, 1), u1), Mul(new Pt(qx, qy, 1), u2));
            if (pt.Inf)
                return false;
            var zi = Inv(pt.Z, P);
            var x = Mod(pt.X * zi * zi, P);
            return Mod(x, N) == r;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
