using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using FruitStore.Data;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

/// <summary>What an APK says about itself.</summary>
public record ApkInfo(string Package, string VersionName, long VersionCode, string Certificate)
{
    /// <summary>Null when the file isn't a signed Android app.</summary>
    public static ApkInfo? Read(Stream file)
    {
        try
        {
            var certificate = CertificateOf(file);
            file.Position = 0;
            using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (certificate == null || zip.GetEntry("classes.dex") == null || zip.GetEntry("AndroidManifest.xml") is not { Length: > 0 and < 2_000_000 } entry) return null;
            var xml = new byte[entry.Length];
            using (var s = entry.Open()) s.ReadExactly(xml);
            return Manifest(xml) is { } m ? new(m.Package, m.Name, m.Code, certificate) : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException or OverflowException) { return null; }
    }

    // Android's binary XML: a string pool, then elements. Only the first element, <manifest>, matters here.
    private static (string Package, string Name, long Code)? Manifest(byte[] b)
    {
        ushort U16(int o) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o));
        int I32(int o) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(o));
        var strings = new List<string>();
        for (var at = 8; at + 8 <= b.Length;)
        {
            int type = U16(at), header = U16(at + 2), size = I32(at + 4);
            if (size < 8) return null;
            if (type == 0x0001)
            {
                int count = I32(at + 8), start = at + I32(at + 20); var utf8 = (I32(at + 16) & 0x100) != 0;
                for (var i = 0; i < count && i < 20_000; i++)
                {
                    var p = start + I32(at + header + i * 4);
                    if (utf8)
                    {
                        p += (b[p] & 0x80) != 0 ? 2 : 1;
                        int n = b[p++]; if ((n & 0x80) != 0) n = (n & 0x7f) << 8 | b[p++];
                        strings.Add(Encoding.UTF8.GetString(b, p, n));
                    }
                    else
                    {
                        int n = U16(p); p += 2; if ((n & 0x8000) != 0) { n = (n & 0x7fff) << 16 | U16(p); p += 2; }
                        strings.Add(Encoding.Unicode.GetString(b, p, n * 2));
                    }
                }
            }
            else if (type == 0x0102)
            {
                var ext = at + header;
                if (strings[I32(ext + 4)] != "manifest") return null;
                string? package = null, name = null; long code = 0;
                for (int i = 0, a = ext + U16(ext + 8); i < U16(ext + 12); i++, a += U16(ext + 10))
                {
                    int raw = I32(a + 8), data = I32(a + 16);
                    var text = raw >= 0 ? strings[raw] : b[a + 15] == 3 ? strings[data] : null;
                    switch (strings[I32(a + 4)]) { case "package": package = text; break; case "versionName": name = text; break; case "versionCode": code = (uint)data; break; }
                }
                return package == null ? null : (package, name ?? code.ToString(), code);
            }
            at += size;
        }
        return null;
    }

    // The signing block (v2/v3) sits right before the zip's file list.
    private static string? CertificateOf(Stream f)
    {
        var tail = new byte[Math.Min(f.Length, 66_000)];
        f.Position = f.Length - tail.Length; f.ReadExactly(tail);
        var end = tail.AsSpan().LastIndexOf("PK\u0005\u0006"u8);
        if (end < 0) return null;
        long directory = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end + 16));
        var foot = new byte[24];
        f.Position = directory - 24; f.ReadExactly(foot);
        if (Encoding.ASCII.GetString(foot, 8, 16) != "APK Sig Block 42") return null;
        var size = BinaryPrimitives.ReadInt64LittleEndian(foot);
        if (size is < 32 or > 5_000_000) return null;
        var block = new byte[size - 24];
        f.Position = directory - size; f.ReadExactly(block);
        for (var at = 0; at + 12 <= block.Length;)
        {
            var length = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(at));
            var id = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(at + 8));
            if (id is 0x7109871a or 0xf05368c0 or 0x1b93ad61)
            {
                static ReadOnlySpan<byte> Part(ReadOnlySpan<byte> s) => s.Slice(4, BinaryPrimitives.ReadInt32LittleEndian(s));
                var signed = Part(Part(Part(block.AsSpan(at + 12)))); // signers → first signer → signed data
                var afterDigests = signed[(4 + BinaryPrimitives.ReadInt32LittleEndian(signed))..];
                return Convert.ToHexString(SHA256.HashData(Part(Part(afterDigests))));
            }
            at = checked(at + 8 + (int)length);
        }
        return null;
    }
}

/// <summary>The customer app offered on the site.</summary>
public class AppReleaseService(AppDbContext db, IWebHostEnvironment env)
{
    public const string Package = "com.alfkhany.store";
    public const long MaxBytes = 50 * 1024 * 1024;
    private readonly string _folder = Path.Combine(env.ContentRootPath, "App_Data", "app");

    public Task<AppRelease?> CurrentAsync() => db.AppReleases.AsNoTracking().Where(r => r.Published).OrderByDescending(r => r.Id).FirstOrDefaultAsync();
    public Task<List<AppRelease>> AllAsync() => db.AppReleases.AsNoTracking().OrderByDescending(r => r.Id).Take(20).ToListAsync();

    public string? PathOf(AppRelease r) => Path.Combine(_folder, Path.GetFileName(r.FileName)) is var p && File.Exists(p) ? p : null;

    /// <summary>Checks and publishes an uploaded app. Returns what is wrong with it, or null.</summary>
    public async Task<string?> PublishAsync(IFormFile? file, bool acceptNewKey)
    {
        if (file is not { Length: > 0 }) return "اختار ملف الـ APK الأول.";
        if (file.Length > MaxBytes) return "الملف أكبر من 50 ميجابايت.";
        await using var input = file.OpenReadStream();
        if (ApkInfo.Read(input) is not { } apk) return "الملف ده مش تطبيق أندرويد موقّع. ارفع الملف اللي طلعه السكريبت زي ما هو.";
        if (apk.Package != Package) return $"ده تطبيق تاني ({apk.Package}). ارفع تطبيق العملاء، مش تطبيق الإدارة.";

        var last = await db.AppReleases.OrderByDescending(r => r.VersionCode).FirstOrDefaultAsync();
        if (last != null && apk.VersionCode <= last.VersionCode) return $"النسخة {apk.VersionName} مش أحدث من اللي مرفوعة ({last.VersionName}). علّي رقم النسخة وابنيه تاني.";
        if (last != null && last.Certificate != apk.Certificate && !acceptNewKey)
            return "التطبيق ده متوقّع بمفتاح مختلف عن النسخة اللي قبله، فالعملاء اللي عندهم التطبيق مش هيقدروا يحدّثوه إلا لما يمسحوه. ابنيه بنفس المفتاح، أو علّم على «موافق على المفتاح الجديد».";

        Directory.CreateDirectory(_folder);
        var name = $"{Guid.NewGuid():N}.apk";
        var full = Path.Combine(_folder, name);
        input.Position = 0;
        string hash;
        await using (var output = new FileStream(full, FileMode.CreateNew)) await input.CopyToAsync(output);
        await using (var saved = File.OpenRead(full)) hash = Convert.ToHexString(await SHA256.HashDataAsync(saved));

        foreach (var r in await db.AppReleases.Where(r => r.Published).ToListAsync()) r.Published = false;
        db.AppReleases.Add(new AppRelease { FileName = name, VersionName = apk.VersionName, VersionCode = apk.VersionCode, Size = file.Length, Sha256 = hash, Certificate = apk.Certificate, Published = true });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task SetPublishedAsync(int id, bool on)
    {
        var all = await db.AppReleases.ToListAsync();
        if (all.All(r => r.Id != id)) return;
        foreach (var r in all) r.Published = on && r.Id == id;
        await db.SaveChangesAsync();
    }

    public Task CountAsync(int id) => db.AppReleases.Where(r => r.Id == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Downloads, r => r.Downloads + 1));
}
