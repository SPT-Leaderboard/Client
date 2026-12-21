using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class WalletCredentials(ISptLogger<WalletCredentials> logger)
{
    private const string StoreName = "wallet-credentials.dat";
    private const string ImportName = "wallet-credentials.txt";
    private const string DpapiHeader = "SPTLB-WALLET-DPAPI-1\n";
    private const string AesHeader = "SPTLB-WALLET-AESGCM-1\n";
    private readonly string _folder = Path.GetDirectoryName(typeof(WalletCredentials).Assembly.Location)
        ?? Path.Combine("user", "mods", "SPT-Leaderboard");
    private readonly ConcurrentDictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private bool _loaded;
    private DateTime _importSeen = DateTime.MinValue;

    internal string? TokenFor(MongoId sessionId)
    {
        string profile = sessionId.ToString().ToLowerInvariant();
        lock (_gate)
        {
            if (!_loaded)
            {
                _loaded = true;
                LoadStore();
            }

            ImportPending();
            if (_tokens.TryGetValue(profile, out var existing))
            {
                return existing;
            }

            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            _tokens[profile] = token;
            if (!SaveStore())
            {
                _tokens.TryRemove(profile, out _);
                return null;
            }

            logger.Info("[SPT Leaderboard] Created a wallet credential for a seasonal profile.");
            return token;
        }
    }

    private string StorePath => Path.Combine(_folder, StoreName);
    private string ImportPath => Path.Combine(_folder, ImportName);

    private void LoadStore()
    {
        try
        {
            if (!File.Exists(StorePath))
            {
                return;
            }

            string text = File.ReadAllText(StorePath, Encoding.ASCII);
            int newline = text.IndexOf('\n');
            if (newline <= 0)
            {
                logger.Warning("[SPT Leaderboard] Wallet credential store has an invalid header.");
                return;
            }

            string header = text[..newline] + "\n";
            byte[] payload;
            try
            {
                payload = Convert.FromBase64String(text[(newline + 1)..].Trim());
            }
            catch (FormatException)
            {
                logger.Warning("[SPT Leaderboard] Wallet credential store has invalid data.");
                return;
            }

            byte[]? plain = header switch
            {
                DpapiHeader when OperatingSystem.IsWindows() => TryUnprotect(UnprotectDpapi, payload),
                AesHeader => TryUnprotect(UnprotectAes, payload),
                _ => null
            };
            if (plain == null)
            {
                logger.Warning("[SPT Leaderboard] Wallet credential store could not be decrypted on this machine.");
                return;
            }

            var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(plain);
            if (entries == null)
            {
                logger.Warning("[SPT Leaderboard] Wallet credential store is empty.");
                return;
            }

            foreach (var (profile, token) in entries)
            {
                if (IsProfile(profile) && IsToken(token))
                {
                    _tokens[profile.ToLowerInvariant()] = token.ToLowerInvariant();
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or CryptographicException or JsonException)
        {
            logger.Warning($"[SPT Leaderboard] Could not read wallet credentials ({error.GetType().Name}).");
        }
    }

    private void ImportPending()
    {
        try
        {
            if (!File.Exists(ImportPath))
            {
                return;
            }

            DateTime stamp = File.GetLastWriteTimeUtc(ImportPath);
            if (stamp == _importSeen)
            {
                return;
            }

            _importSeen = stamp;
            string[] lines = File.ReadAllLines(ImportPath);
            var imported = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index].Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    logger.Warning($"[SPT Leaderboard] Wallet credentials line {index + 1} must be profileId=token.");
                    return;
                }

                string profile = line[..separator].Trim();
                string token = line[(separator + 1)..].Trim();
                if (!IsProfile(profile) || !IsToken(token))
                {
                    logger.Warning($"[SPT Leaderboard] Wallet credentials line {index + 1} has an invalid profile ID or token.");
                    return;
                }

                imported[profile.ToLowerInvariant()] = token.ToLowerInvariant();
            }

            if (imported.Count == 0)
            {
                logger.Warning("[SPT Leaderboard] Wallet credentials file has no entries.");
                return;
            }

            foreach (var (profile, token) in imported)
            {
                _tokens[profile] = token;
            }

            if (!SaveStore())
            {
                foreach (string profile in imported.Keys)
                {
                    _tokens.TryRemove(profile, out _);
                }

                _importSeen = DateTime.MinValue;
                return;
            }

            File.Delete(ImportPath);
            logger.Info($"[SPT Leaderboard] Imported {imported.Count} wallet credential(s).");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or CryptographicException)
        {
            logger.Warning($"[SPT Leaderboard] Could not import wallet credentials ({error.GetType().Name}).");
        }
    }

    private bool SaveStore()
    {
        try
        {
            byte[] plain = JsonSerializer.SerializeToUtf8Bytes(
                new SortedDictionary<string, string>(_tokens, StringComparer.OrdinalIgnoreCase));
            string header;
            byte[] protectedBytes;
            if (OperatingSystem.IsWindows())
            {
                header = DpapiHeader;
                protectedBytes = ProtectDpapi(plain);
            }
            else
            {
                header = AesHeader;
                protectedBytes = ProtectAes(plain);
            }

            string temporary = StorePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, header + Convert.ToBase64String(protectedBytes), Encoding.ASCII);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            File.Move(temporary, StorePath, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or CryptographicException)
        {
            logger.Warning($"[SPT Leaderboard] Could not save wallet credentials ({error.GetType().Name}).");
            return false;
        }
    }

    private static bool IsProfile(string value) =>
        value.Length == 24 && value.All(Uri.IsHexDigit);

    private static bool IsToken(string value) =>
        value.Length == 64 && value.All(Uri.IsHexDigit);

    private static byte[]? TryUnprotect(Func<byte[], byte[]> unprotect, byte[] payload)
    {
        try
        {
            return unprotect(payload);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static byte[] ProtectDpapi(byte[] data)
    {
        var input = ToBlob(data);
        try
        {
            if (!CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
            {
                throw new CryptographicException(Marshal.GetLastWin32Error());
            }

            try
            {
                return FromBlob(output);
            }
            finally
            {
                LocalFree(output.pbData);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }

    private static byte[] UnprotectDpapi(byte[] data)
    {
        var input = ToBlob(data);
        try
        {
            if (!CryptUnprotectData(ref input, out var description, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0,
                    out var output))
            {
                throw new CryptographicException(Marshal.GetLastWin32Error());
            }

            try
            {
                return FromBlob(output);
            }
            finally
            {
                LocalFree(output.pbData);
                if (description != IntPtr.Zero)
                {
                    LocalFree(description);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }

    private static byte[] ProtectAes(byte[] plain)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] tag = new byte[16];
        byte[] cipher = new byte[plain.Length];
        using var aes = new AesGcm(DeriveKey(), 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        byte[] result = new byte[nonce.Length + cipher.Length + tag.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, nonce.Length);
        Buffer.BlockCopy(cipher, 0, result, nonce.Length, cipher.Length);
        Buffer.BlockCopy(tag, 0, result, nonce.Length + cipher.Length, tag.Length);
        return result;
    }

    private static byte[] UnprotectAes(byte[] payload)
    {
        if (payload.Length < 28)
        {
            throw new CryptographicException("Wallet credential data is too short.");
        }

        byte[] nonce = payload[..12];
        byte[] cipher = payload[12..^16];
        byte[] tag = payload[^16..];
        byte[] plain = new byte[cipher.Length];
        using var aes = new AesGcm(DeriveKey(), 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return plain;
    }

    private static byte[] DeriveKey()
    {
        string machine = Environment.MachineName;
        try
        {
            if (File.Exists("/etc/machine-id"))
            {
                machine = File.ReadAllText("/etc/machine-id").Trim();
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(
            $"SPTLB.WalletCredentials.v1|{machine}|{Environment.UserName}"));
    }

    private static DataBlob ToBlob(byte[] data)
    {
        IntPtr buffer = Marshal.AllocHGlobal(data.Length);
        Marshal.Copy(data, 0, buffer, data.Length);
        return new DataBlob { cbData = data.Length, pbData = buffer };
    }

    private static byte[] FromBlob(DataBlob blob)
    {
        byte[] result = new byte[blob.cbData];
        Marshal.Copy(blob.pbData, result, 0, blob.cbData);
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        internal int cbData;
        internal IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn, string? szDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved,
        IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn, out IntPtr ppszDataDescr, IntPtr pOptionalEntropy, IntPtr pvReserved,
        IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
