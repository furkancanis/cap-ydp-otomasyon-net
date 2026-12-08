using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Npgsql;

namespace CapYdp.Infrastructure;

/// <summary>postgres://kullanici:sifre@host:5432/db?sslmode=require  ->  Npgsql bağlantı metni</summary>
public static class DbUrl
{
    public static string ToConnectionString(string value)
    {
        value = value.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return value; // zaten Npgsql biçiminde
        }
        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            MaxPoolSize = 20,
            Timeout = 30,
        };
        var query = uri.Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                b.SslMode = kv[1].ToLowerInvariant() switch
                {
                    "disable" => SslMode.Disable,
                    "allow" => SslMode.Allow,
                    "prefer" => SslMode.Prefer,
                    "verify-ca" => SslMode.VerifyCA,
                    "verify-full" => SslMode.VerifyFull,
                    _ => SslMode.Require,
                };
            }
        }
        return b.ConnectionString;
    }
}

/// <summary>PBKDF2-SHA256 parola özeti (210.000 tur, rastgele tuz). Ek paket gerektirmez.</summary>
public static class Passwords
{
    private const int Iterations = 210_000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        try
        {
            var p = stored.Split('$');
            if (p.Length != 4 || p[0] != "pbkdf2")
            {
                return false;
            }
            var iter = int.Parse(p[1]);
            var salt = Convert.FromBase64String(p[2]);
            var expected = Convert.FromBase64String(p[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iter, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Kullanıcı bulunamadığında da aynı süre harcansın diye kullanılan sahte özet</summary>
    public static readonly string Dummy = Hash("sahte-parola-zamanlama");

    public static string Random(int len = 12)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var sb = new StringBuilder();
        for (var i = 0; i < len - 2; i++)
        {
            sb.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);
        }
        sb.Append(RandomNumberGenerator.GetInt32(10, 100));
        return sb.ToString();
    }

    /// <summary>Sık kullanılan / tahmin edilebilir şifreler (küçük harfe çevrilmiş; sondaki rakam ve işaretler atılarak da karşılaştırılır)</summary>
    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        "123456", "1234567", "12345678", "123456789", "1234567890", "12345678910", "111111", "000000", "121212", "123123", "654321", "112233",
        "password", "passw0rd", "password1", "parola", "sifre", "şifre", "sifre123", "parola123", "qwerty", "qwertyuiop", "asdfgh", "asdfghjkl", "zxcvbnm",
        "abc123", "abcdef", "iloveyou", "admin", "administrator", "root", "welcome", "letmein", "monkey", "dragon", "master", "football", "baseball",
        "sunshine", "princess", "shadow", "superman", "trustno1", "starwars", "whatever", "freedom", "mustang", "michael", "jennifer", "computer",
        "galatasaray", "fenerbahce", "fenerbahçe", "besiktas", "beşiktaş", "trabzonspor", "konyaspor", "selcuk", "selçuk", "selcukuniversitesi",
        "konya", "istanbul", "ankara", "izmir", "turkiye", "türkiye", "turkey", "ataturk", "atatürk", "mustafa", "mehmet", "ahmet", "ayse", "ayşe",
        "fatma", "ali", "elif", "zeynep", "emre", "can", "deniz", "aşkım", "askim", "sevgilim", "canim", "canım", "bebegim", "hayatim", "seniseviyorum",
        "ogrenci", "öğrenci", "koordinator", "koordinatör", "baskan", "başkan", "bolumbaskani", "universite", "üniversite", "muhendis", "bilgisayar",
        "cap", "ydp", "yandal", "ciftanadal", "otomasyon", "lacivert", "sari", "sarı", "test", "deneme", "demo", "guest", "misafir", "kullanici",
        "qazwsx", "1q2w3e4r", "1q2w3e", "q1w2e3r4", "zaq12wsx", "aaaaaa", "abcd1234", "pass1234", "changeme", "default", "secret", "gizli",
    };

    private static string Fold(string s) => s.ToLowerInvariant()
        .Replace('ı', 'i').Replace('İ', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c');

    private static bool HasRun(string s)
    {
        const string seqs = "abcdefghijklmnopqrstuvwxyz|0123456789|qwertyuiop|asdfghjkl|zxcvbnm";
        var f = Fold(s);
        for (var i = 0; i + 4 <= f.Length; i++)
        {
            var part = f.Substring(i, 4);
            if (part.Distinct().Count() == 1)
            {
                return true; // aaaa, 1111
            }
            var rev = new string(part.Reverse().ToArray());
            if (seqs.Contains(part) || seqs.Contains(rev))
            {
                return true; // 1234, abcd, qwer, 4321
            }
        }
        return false;
    }

    /// <summary>Şifre politikası. Hata yoksa null döner. Kullanıcı adı ve ad-soyad parçaları şifrede geçemez.</summary>
    public static string? PolicyError(string pw, string? username = null, string? fullName = null)
    {
        if (pw.Length < 10)
        {
            return "Şifre en az 10 karakter olmalıdır.";
        }
        if (pw.Length > 128)
        {
            return "Şifre en fazla 128 karakter olabilir.";
        }
        var classes = (pw.Any(char.IsLower) ? 1 : 0) + (pw.Any(char.IsUpper) ? 1 : 0) + (pw.Any(char.IsDigit) ? 1 : 0) + (pw.Any(ch => !char.IsLetterOrDigit(ch)) ? 1 : 0);
        if (classes < 3)
        {
            return "Şifre küçük harf, büyük harf, rakam ve işaret türlerinden en az üçünü içermelidir.";
        }
        var f = Fold(pw);
        var core = f.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '!', '.', '*', '?', '@', '#', '_', '-', '+', '$');
        var head = f.TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '!', '.', '*', '?', '@', '#', '_', '-', '+', '$');
        if (Common.Contains(f) || Common.Contains(core) || Common.Contains(head) || Common.Contains(core.TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')))
        {
            return "Bu şifre çok yaygın veya kolay tahmin edilebilir. Başka bir şifre seçin.";
        }
        if (HasRun(pw))
        {
            return "Şifre 1234, abcd, qwer veya aaaa gibi ardışık/tekrarlı dizi içeremez.";
        }
        if (!string.IsNullOrWhiteSpace(username) && username.Length >= 3 && f.Contains(Fold(username)))
        {
            return "Şifre kullanıcı adınızı içeremez.";
        }
        foreach (var part in (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Length >= 3 && f.Contains(Fold(part)))
            {
                return "Şifre adınızı veya soyadınızı içeremez.";
            }
        }
        return null;
    }
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    public static string Encode(object? value) => JsonSerializer.Serialize(value, Options);

    public static T? Decode<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch
        {
            return default;
        }
    }

    public static string Sha256Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static string Sha256Hex(string s) => Sha256Hex(Encoding.UTF8.GetBytes(s));
}
