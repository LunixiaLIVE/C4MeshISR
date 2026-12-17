using System;
using System.Text;

namespace IngameScript
{
    // =============================================
    // COMSEC (optional)
    // =============================================
    // Only used when [C4 COMSEC] Enabled=true. In a single-faction mesh the game already
    // keeps enemies from receiving IGC at all, so this is for odd cases (cross-faction,
    // Share-with-All PBs). Every grid in the mesh must use the same key and salt.
    //
    // Sealed frame words: [0] nonce [1] sent-at [2] byte length [3..] UTF-8 data [last] CHECK,
    // enciphered as one XXTEA block, then Base64. A wrong key, a changed bit or an old frame
    // fails the CHECK/age test and the frame is dropped.
    public partial class Program
    {
        public class COMSEC
        {
            const uint DELTA = 0x9E3779B9, CHECK = 0xC4157A7E;

            readonly uint[] _base;
            readonly uint _rotation, _maxAge;
            readonly Random _rng = new Random();
            uint[] _key, _prevKey;
            uint _epoch;

            public COMSEC(string passphrase, string salt, uint rotationSeconds, uint maxAgeSeconds, int stretch = 64)
            {
                _rotation = Math.Max(1, rotationSeconds); _maxAge = maxAgeSeconds;
                _base = new uint[4];
                string input = salt + "\u0000" + passphrase;
                for (int s = 0; s < 4; s++)
                {
                    uint h = 0x811C9DC5 ^ (uint)s * DELTA;
                    foreach (char c in input) h = (h ^ c) * 0x01000193;
                    _base[s] = h;
                }
                var w = new uint[] { 0x53414C54, 0x43344953, 0, 0 };
                for (int i = 0; i < stretch; i++)
                {
                    Xxtea(w, _base, true);
                    for (int j = 0; j < 4; j++) _base[j] ^= w[j];
                }
            }

            public string Seal(string text)
            {
                Rotate();
                byte[] data = Encoding.UTF8.GetBytes(text);
                var v = new uint[4 + (data.Length + 3) / 4];
                v[0] = (uint)_rng.Next();
                v[1] = Now();
                v[2] = (uint)data.Length;
                Buffer.BlockCopy(data, 0, v, 12, data.Length);
                v[v.Length - 1] = CHECK;
                Xxtea(v, _key, true);
                var b = new byte[v.Length * 4];
                Buffer.BlockCopy(v, 0, b, 0, b.Length);
                return Convert.ToBase64String(b);
            }

            // Returns plaintext, or null if forged, corrupted, wrong key or stale.
            public string Open(string wire)
            {
                Rotate();
                return Open(wire, _key) ?? Open(wire, _prevKey);
            }

            string Open(string wire, uint[] key)
            {
                byte[] b;
                try { b = Convert.FromBase64String(wire); } catch { return null; }
                if (b.Length < 16 || b.Length % 4 != 0) return null;
                var v = new uint[b.Length / 4];
                Buffer.BlockCopy(b, 0, v, 0, b.Length);
                Xxtea(v, key, false);
                uint len = v[2], age = Now() - v[1];
                if (v[v.Length - 1] != CHECK || len > b.Length - 16 || age > _maxAge) return null;
                Buffer.BlockCopy(v, 0, b, 0, b.Length);
                return Encoding.UTF8.GetString(b, 12, (int)len);
            }

            void Rotate()
            {
                uint ep = Now() / _rotation;
                if (_key != null && ep == _epoch) return;
                _prevKey = _key != null && ep == _epoch + 1 ? _key : Derive(ep - 1);
                _key = Derive(ep);
                _epoch = ep;
            }

            // Per-epoch key: the epoch number enciphered under the stretched base key
            uint[] Derive(uint epoch)
            {
                var w = new uint[] { epoch, 0x43344953, ~epoch, 0x52534543 };
                Xxtea(w, _base, true);
                return w;
            }

            // Standard XXTEA (Wheeler & Needham 1998), encrypt and decrypt in one loop
            public static void Xxtea(uint[] v, uint[] k, bool enc)
            {
                int n = v.Length, rounds = 6 + 52 / n;
                uint sum = enc ? 0 : (uint)rounds * DELTA;
                while (rounds-- > 0)
                {
                    if (enc) sum += DELTA;
                    uint e = sum >> 2 & 3;
                    for (int i = 0; i < n; i++)
                    {
                        int p = enc ? i : n - 1 - i;
                        uint y = v[(p + 1) % n], z = v[(p + n - 1) % n],
                             m = ((z >> 5 ^ y << 2) + (y >> 3 ^ z << 4)) ^ ((sum ^ y) + (k[(p & 3) ^ e] ^ z));
                        v[p] = enc ? v[p] + m : v[p] - m;
                    }
                    if (!enc) sum -= DELTA;
                }
            }
        }
    }
}
