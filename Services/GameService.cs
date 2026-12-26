using System.Buffers.Binary;
using System.Security.Cryptography;
using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

public record GameScore(int Rank, string Name, int Score, bool Me, string? Note = null);

/// <summary>One player's best round of a week, as the admin sees it.</summary>
public record GameEntry(int Rank, string UserId, string Name, string? Email, int Score, int Served, int Rounds, double TapsPerSecond, DateTime PlayedAt, GameMode Mode = GameMode.Quick)
{
    /// <summary>Faster than people normally tap for minutes on end: worth a look before giving a prize.</summary>
    public bool Suspicious => TapsPerSecond > (Mode == GameMode.Shop ? 2 : 4.5);
}

public record GameAccessState(bool CanPlay, string? Reason, GameSettings Settings);

/// <summary>Rounds, boards, challenges, winners and their prizes.</summary>
public class GameService(AppDbContext db, IAdminNotificationService notifier, StoreMailer mailer)
{
    public async Task<GameSettings> SettingsAsync()
    {
        var row = await db.GameSettings.OrderBy(s => s.Id).FirstOrDefaultAsync();
        if (row == null) db.GameSettings.Add(row = new GameSettings());
        return row;
    }

    // ── The week: Saturday to Friday, Cairo time ────
    public static DateTime WeekOf(DateTime utc)
    {
        var day = utc.ToCairo().Date;
        return day.AddDays(-(((int)day.DayOfWeek + 1) % 7));
    }
    public static DateTime ThisWeek => WeekOf(DateTime.UtcNow);
    public static string WeekName(DateTime week) => $"من {week:d/M} لـ {week.AddDays(6):d/M}";

    public static string? PrizeText(int orders, int days) => orders switch
    {
        GameSettings.NoPrize => null,
        GameSettings.EveryOrder => days == 7 ? "توصيل مجاني طول الأسبوع" : $"توصيل مجاني لمدة {days} يوم",
        1 => "توصيل مجاني على أوردر",
        2 => "توصيل مجاني على أوردرين",
        <= 10 => $"توصيل مجاني على {orders} أوردرات",
        _ => $"توصيل مجاني على {orders} أوردر"
    };

    /// <summary>What a score is counted in.</summary>
    public static string Unit(GameMode mode) => mode == GameMode.Shop ? "جنيه" : "نقطة";
    public static string ModeName(GameMode mode) => mode == GameMode.Shop ? "إدارة المحل" : "الوردية السريعة";

    /// <summary>
    /// Moves the prizes to the other game. When people already played for them this week, the week ends by the
    /// rules it started with and the change waits for Saturday.
    /// </summary>
    public async Task SetPrizeModeAsync(GameSettings s, GameMode mode)
    {
        if (mode == s.PrizeMode) return;
        if (s.PrizeFrom > ThisWeek) s.PrizeFrom = null; // takes back a change that hadn't started
        else s.PrizeFrom = await Counted(ThisWeek, s.PrizeModeFor(ThisWeek)).AnyAsync() ? ThisWeek.AddDays(7) : ThisWeek;
        s.PrizeMode = mode;
    }

    // ── Who may play ────────────────────────────────
    public async Task<GameAccessState> AccessAsync(string? userId, bool isAdmin)
    {
        var s = await SettingsAsync();
        if (isAdmin) return new(true, null, s);
        var rule = userId == null ? null : await db.GameAccess.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId);
        if (rule is { Allowed: false }) return new(false, "اللعبة مش متاحة لحسابك. لو شايف إن ده غلط، ابعتلنا من صفحة المساعدة.", s);
        return s.Open || rule is { Allowed: true } ? new(true, null, s) : new(false, s.ClosedMessage, s);
    }

    // ── Rounds ──────────────────────────────────────
    private static (int Score, int Served, int Ticks, int Taps)? Replay(GameMode mode, uint seed, int[] log) => mode switch
    {
        GameMode.Quick => GameSim.Replay(seed, log) is { } q ? (q.Score, q.Served, q.Tick, log.Length / 2) : null,
        GameMode.Shop => ShopSim.Replay(seed, log) is { } s ? (s.Score, s.Served, s.Tick, s.Acts) : null,
        _ => null
    };

    public async Task<(GameRun? Run, string? Error)> SubmitAsync(string userId, GameMode mode, uint seed, int[] log, GameChallenge? challenge)
    {
        if (Replay(mode, seed, log) is not { Score: > 0 } sim) return (null, "الدور ده ما اتحسبش.");

        var bytes = new byte[4 + log.Length * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, seed);
        Buffer.BlockCopy(log, 0, bytes, 4, log.Length * 4);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var challengeId = challenge?.Id;

        if (await db.GameRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Hash == hash && r.ChallengeId == challengeId) is { } known)
            return known.UserId == userId ? (known, null) : (null, "الدور ده اتسجّل قبل كده.");

        var run = new GameRun
        {
            Mode = mode, UserId = userId, ChallengeId = challengeId, Week = ThisWeek, Hash = hash,
            Score = sim.Score, Served = sim.Served, Ticks = sim.Ticks, Taps = sim.Taps
        };
        db.GameRuns.Add(run);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) when (db.GameRuns.AsNoTracking().Any(r => r.Hash == hash && r.ChallengeId == challengeId))
        {
            db.ChangeTracker.Clear(); // the same round arrived twice at once
            return (await db.GameRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Hash == hash && r.ChallengeId == challengeId && r.UserId == userId), null);
        }
        if (challenge == null) await RemindAsync();
        return (run, null);
    }

    /// <summary>Tells the admins, once, that a finished week is waiting for its winners.</summary>
    private async Task RemindAsync()
    {
        var last = ThisWeek.AddDays(-7);
        var s = await SettingsAsync();
        if (s.RemindedWeek >= last || !await WaitingAsync(last)) return;
        s.RemindedWeek = last;
        await db.SaveChangesAsync();
        await notifier.NotifyAsync(AdminNotificationType.Game, "أسبوع اللعبة خلص", $"راجع ترتيب الأسبوع ({WeekName(last)}) وأعلن الفايزين.", "/Admin/Game");
    }

    // ── Boards ──────────────────────────────────────
    // Admins, blocked accounts and excluded rounds never take a place.
    private IQueryable<GameRun> Counted(DateTime? week, GameMode mode) =>
        db.GameRuns.AsNoTracking().Where(r => r.Mode == mode && r.ChallengeId == null && !r.Excluded && (week == null || r.Week == week)
            && !db.GameAccess.Any(a => a.UserId == r.UserId && !a.Allowed)
            && (r.User.LockoutEnd == null || r.User.LockoutEnd < DateTimeOffset.UtcNow)
            && !db.UserRoles.Any(ur => ur.UserId == r.UserId && db.Roles.Any(x => x.Id == ur.RoleId && x.Name == "Admin")));

    private static string PublicName(string first, string last) =>
        string.IsNullOrWhiteSpace(first) ? "لاعب" : string.IsNullOrWhiteSpace(last) ? first.Trim() : $"{first.Trim()} {last.Trim()[0]}.";

    /// <summary>Each player's best round. Equal scores: whoever got there first is ahead.</summary>
    private IQueryable<GameRun> BestOf(DateTime? week, GameMode mode) => Counted(week, mode).Where(r => !db.GameRuns.Any(o =>
        o.UserId == r.UserId && o.Mode == mode && o.ChallengeId == null && !o.Excluded && (week == null || o.Week == week)
        && (o.Score > r.Score || (o.Score == r.Score && o.Id < r.Id))));

    public async Task<(List<GameScore> Rows, GameScore? Me)> BoardAsync(GameMode mode, DateTime? week, string? me, int count = 50)
    {
        var top = await BestOf(week, mode).OrderByDescending(r => r.Score).ThenBy(r => r.Id).Take(count)
            .Select(r => new { r.UserId, r.Score, r.User.FirstName, r.User.LastName }).ToListAsync();
        var rows = top
            .Select((r, i) => new GameScore(i + 1, PublicName(r.FirstName, r.LastName), r.Score, r.UserId == me)).ToList();
        var mine = rows.FirstOrDefault(r => r.Me);
        if (mine == null && me != null && await RankAsync(mode, week, me) is { } rank)
        {
            var u = await db.Users.AsNoTracking().FirstAsync(x => x.Id == me);
            mine = new GameScore(rank.Rank, PublicName(u.FirstName, u.LastName), rank.Score, true);
        }
        return (rows, mine);
    }

    /// <summary>A player's place, best score, and how far the next player up is.</summary>
    public async Task<(int Rank, int Score, int? ToNext)?> RankAsync(GameMode mode, DateTime? week, string userId)
    {
        var mine = await BestOf(week, mode).FirstOrDefaultAsync(r => r.UserId == userId);
        if (mine == null) return null;
        var ahead = BestOf(week, mode).Where(b => b.UserId != userId && (b.Score > mine.Score || (b.Score == mine.Score && b.Id < mine.Id)));
        var rank = await ahead.CountAsync() + 1;
        int? next = rank == 1 ? null : await ahead.MinAsync(b => b.Score) - mine.Score + 1;
        return (rank, mine.Score, next);
    }

    public async Task<List<GameEntry>> EntriesAsync(DateTime week, GameMode mode, int count = 20)
    {
        var top = await BestOf(week, mode).Include(r => r.User).OrderByDescending(r => r.Score).ThenBy(r => r.Id).Take(count).ToListAsync();
        var ids = top.Select(t => t.UserId).ToList();
        var rounds = await Counted(week, mode).Where(r => ids.Contains(r.UserId)).GroupBy(r => r.UserId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count);
        return top.Select((r, i) => new GameEntry(i + 1, r.UserId, $"{r.User.FirstName} {r.User.LastName}".Trim(), r.User.Email, r.Score, r.Served, rounds[r.UserId],
            Math.Round(r.Taps * 30.0 / Math.Max(1, r.Ticks), 1), r.CreatedAt, mode)).ToList();
    }

    /// <summary>Takes a player's rounds of one week off the boards.</summary>
    public Task<int> ExcludeAsync(string userId, DateTime week) =>
        db.GameRuns.Where(r => r.UserId == userId && r.Week == week && r.ChallengeId == null).ExecuteUpdateAsync(s => s.SetProperty(r => r.Excluded, true));

    // ── Friends ─────────────────────────────────────
    public Task<GameChallenge?> FindChallengeAsync(string? code) =>
        string.IsNullOrWhiteSpace(code) || code.Length > 12 ? Task.FromResult<GameChallenge?>(null)
            : db.GameChallenges.AsNoTracking().Include(c => c.User).FirstOrDefaultAsync(c => c.Code == code);

    public async Task<(GameChallenge? Challenge, string? Error)> ChallengeAsync(string userId, GameMode mode, uint seed, int[] log)
    {
        if (Replay(mode, seed, log) is not { Score: > 0 }) return (null, "الدور ده ما اتحسبش.");
        var challenge = await db.GameChallenges.FirstOrDefaultAsync(c => c.UserId == userId && c.Seed == seed && c.Mode == mode);
        if (challenge == null)
        {
            challenge = new GameChallenge { Mode = mode, UserId = userId, Seed = seed, Code = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 7) };
            db.GameChallenges.Add(challenge);
            await db.SaveChangesAsync();
        }
        var (_, error) = await SubmitAsync(userId, mode, seed, log, challenge);
        return error == null ? (challenge, null) : (null, error);
    }

    public async Task<List<GameScore>> ChallengeScoresAsync(int challengeId, string? me)
    {
        var rows = await db.GameRuns.AsNoTracking().Where(r => r.ChallengeId == challengeId && !r.Excluded)
            .Select(r => new { r.UserId, r.Score, r.CreatedAt, r.User.FirstName, r.User.LastName }).ToListAsync();
        return rows.GroupBy(r => r.UserId).Select(g => g.OrderByDescending(r => r.Score).ThenBy(r => r.CreatedAt).First())
            .OrderByDescending(r => r.Score).ThenBy(r => r.CreatedAt).Take(50)
            .Select((r, i) => new GameScore(i + 1, PublicName(r.FirstName, r.LastName), r.Score, r.UserId == me)).ToList();
    }

    public Task<List<GameChallenge>> MyChallengesAsync(string userId) =>
        db.GameChallenges.AsNoTracking().Include(c => c.User).Where(c => c.UserId == userId || c.Runs.Any(r => r.UserId == userId))
            .OrderByDescending(c => c.CreatedAt).Take(8).ToListAsync();

    // ── Winners and prizes ──────────────────────────
    public async Task<bool> WaitingAsync(DateTime week) =>
        week < ThisWeek && !await db.GameWinners.AnyAsync(w => w.Week == week) && await Counted(week, (await SettingsAsync()).PrizeModeFor(week)).AnyAsync();

    /// <summary>Finished weeks of the last two months that nobody announced yet, oldest first.</summary>
    public async Task<List<DateTime>> WaitingWeeksAsync()
    {
        var from = ThisWeek.AddDays(-56);
        var s = await SettingsAsync();
        var weeks = new List<DateTime>();
        foreach (var mode in Enum.GetValues<GameMode>())
            weeks.AddRange((await Counted(null, mode).Where(r => r.Week < ThisWeek && r.Week >= from && !db.GameWinners.Any(w => w.Week == r.Week)).Select(r => r.Week).Distinct().ToListAsync())
                .Where(w => s.PrizeModeFor(w) == mode));
        return weeks.Order().ToList();
    }

    public async Task<string?> AnnounceAsync(DateTime week)
    {
        week = week.Date;
        if (week >= ThisWeek) return "الأسبوع لسه ما خلصش.";
        if (await db.GameWinners.AnyAsync(w => w.Week == week)) return "فايزين الأسبوع ده اتعلنوا قبل كده.";
        var s = await SettingsAsync();
        var mode = s.PrizeModeFor(week);
        var top = await EntriesAsync(week, mode, 3);
        if (top.Count == 0) return "محدش لعب في الأسبوع ده.";

        var now = DateTime.UtcNow;
        var winners = top.Select(t => new GameWinner
        {
            Week = week, Mode = mode, Rank = t.Rank, UserId = t.UserId, Score = t.Score,
            Orders = s.Rewards ? s.PrizeFor(t.Rank) : GameSettings.NoPrize, ValidFrom = now, ValidUntil = now.AddDays(s.RewardDays)
        }).ToList();
        db.GameWinners.AddRange(winners);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return "فايزين الأسبوع ده اتعلنوا قبل كده."; }
        foreach (var (w, t) in winners.Zip(top))
            if (t.Email != null) await mailer.GameWonAsync(t.Email, t.Name, w.Rank, PrizeText(w.Orders, s.RewardDays));
        return null;
    }

    public Task<List<GameWinner>> WinnersAsync(int weeks = 6)
    {
        var from = ThisWeek.AddDays(-7 * weeks);
        return db.GameWinners.AsNoTracking().Include(w => w.User).Where(w => w.Week >= from).OrderByDescending(w => w.Week).ThenBy(w => w.Rank).ToListAsync();
    }

    public async Task<List<GameScore>> LastWinnersAsync(string? me)
    {
        var all = await WinnersAsync();
        return all.Where(w => w.Week == all[0].Week)
            .Select(w => new GameScore(w.Rank, PublicName(w.User.FirstName, w.User.LastName), w.Score, w.UserId == me, PrizeText(w.Orders, Days(w)))).ToList();
    }
    public Task<GameMode> LastWinnersModeAsync() => db.GameWinners.AsNoTracking().OrderByDescending(w => w.Week).Select(w => w.Mode).FirstOrDefaultAsync();
    public static int Days(GameWinner w) => (int)Math.Round((w.ValidUntil - w.ValidFrom).TotalDays);

    private IQueryable<GameWinner> Usable(string userId)
    {
        var now = DateTime.UtcNow;
        return db.GameWinners.Where(w => w.UserId == userId && w.ValidFrom <= now && w.ValidUntil > now
            && (w.Orders == GameSettings.EveryOrder || w.Used < w.Orders)).OrderBy(w => w.ValidUntil);
    }

    /// <summary>The free delivery this customer's next order gets, if any.</summary>
    public async Task<GameWinner?> ActivePrizeAsync(string? userId) => userId == null ? null : await Usable(userId).AsNoTracking().FirstOrDefaultAsync();

    public static string PrizeLeft(GameWinner w) => w.Orders == GameSettings.EveryOrder
        ? $"توصيلك مجاني على كل طلباتك لحد {w.ValidUntil.ToCairo():d/M}"
        : $"ليك {(w.Orders - w.Used) switch { 1 => "توصيلة مجانية", 2 => "توصيلتين مجاني", var n => $"{n} توصيلات مجاني" }} لحد {w.ValidUntil.ToCairo():d/M}";

    /// <summary>Uses one free delivery, inside the caller's transaction. Returns the prize's id.</summary>
    public async Task<int?> TryUsePrizeAsync(string? userId)
    {
        if (await ActivePrizeAsync(userId) is not { } prize) return null;
        // The limit is part of the UPDATE, so two orders at once can't share the last delivery.
        var used = await db.GameWinners.Where(w => w.Id == prize.Id && (w.Orders == GameSettings.EveryOrder || w.Used < w.Orders))
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.Used, w => w.Used + 1));
        return used == 1 ? prize.Id : null;
    }

    // ── Player access ───────────────────────────────
    public Task<List<GameAccess>> RulesAsync() => db.GameAccess.AsNoTracking().Include(a => a.User).OrderByDescending(a => a.UpdatedAt).ToListAsync();

    /// <summary>true: always in; false: kept out; null: back to what everyone gets.</summary>
    public async Task<bool> SetAccessAsync(string userId, bool? allowed)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId)) return false;
        var rule = await db.GameAccess.FindAsync(userId);
        if (allowed is { } a)
        {
            if (rule == null) db.GameAccess.Add(rule = new GameAccess { UserId = userId });
            (rule.Allowed, rule.UpdatedAt) = (a, DateTime.UtcNow);
        }
        else if (rule != null) db.GameAccess.Remove(rule);
        await db.SaveChangesAsync();
        return true;
    }

    public Task<List<ApplicationUser>> FindPlayersAsync(string? search)
    {
        var s = search?.Trim();
        if (string.IsNullOrEmpty(s)) return Task.FromResult(new List<ApplicationUser>());
        return db.Users.AsNoTracking().Where(u => u.FirstName.Contains(s) || u.LastName.Contains(s) || u.Email!.Contains(s) || u.PhoneNumber!.Contains(s) || (u.FirstName + " " + u.LastName).Contains(s))
            .OrderBy(u => u.FirstName).Take(12).ToListAsync();
    }

    public async Task<(int Players, int Rounds)> WeekCountsAsync(DateTime week) =>
        (await db.GameRuns.Where(r => r.Week == week).Select(r => r.UserId).Distinct().CountAsync(), await db.GameRuns.CountAsync(r => r.Week == week));

    public Task SaveAsync() => db.SaveChangesAsync();
}
