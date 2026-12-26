using System.ComponentModel.DataAnnotations;

namespace FruitStore.Models;

/// <summary>The two games: serving orders against the clock, and running the shop for a week.</summary>
public enum GameMode : byte { Quick = 0, Shop = 1 }

/// <summary>The admin's switches for the game. One row.</summary>
public class GameSettings
{
    public const int NoPrize = 0, EveryOrder = -1;

    public int Id { get; set; }
    public bool Open { get; set; } = true;
    /// <summary>Playing for the weekly and all-time boards.</summary>
    public bool PublicPlay { get; set; } = true;
    public bool FriendsPlay { get; set; } = true;
    public bool QuickPlay { get; set; } = true;
    public bool ShopPlay { get; set; } = true;
    public bool ShowBoard { get; set; } = true;
    public bool Rewards { get; set; } = true;
    [MaxLength(200)] public string? ClosedMessage { get; set; }

    // Free deliveries per place: a number of orders, EveryOrder, or NoPrize.
    public int Prize1 { get; set; } = EveryOrder;
    public int Prize2 { get; set; } = 2;
    public int Prize3 { get; set; } = 1;
    public int RewardDays { get; set; } = 7;

    /// <summary>The game whose board wins the prizes, from the week in PrizeFrom on; the other one before it.</summary>
    public GameMode PrizeMode { get; set; }
    public DateTime? PrizeFrom { get; set; }
    public GameMode PrizeModeFor(DateTime week) => PrizeFrom is { } from && week < from ? (PrizeMode == GameMode.Quick ? GameMode.Shop : GameMode.Quick) : PrizeMode;

    /// <summary>The last finished week the admins were reminded about.</summary>
    public DateTime? RemindedWeek { get; set; }

    public int PrizeFor(int rank) => rank switch { 1 => Prize1, 2 => Prize2, 3 => Prize3, _ => NoPrize };
}

/// <summary>Someone the admin let in while the game is closed, or kept out while it is open.</summary>
public class GameAccess
{
    [Key, MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public bool Allowed { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ApplicationUser User { get; set; } = null!;
}

/// <summary>One finished round, after the server replayed it.</summary>
public class GameRun
{
    public int Id { get; set; }
    public GameMode Mode { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    /// <summary>Null for a public round; a round against friends counts only inside its challenge.</summary>
    public int? ChallengeId { get; set; }
    /// <summary>The Saturday (Cairo) of the week the server received it in.</summary>
    public DateTime Week { get; set; }
    public int Score { get; set; }
    public int Served { get; set; }
    public int Ticks { get; set; }
    public int Taps { get; set; }
    /// <summary>Fingerprint of the seed and taps: the same round counts once.</summary>
    [MaxLength(64)] public string Hash { get; set; } = string.Empty;
    /// <summary>Left out of the boards by an admin.</summary>
    public bool Excluded { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public GameChallenge? Challenge { get; set; }
}

/// <summary>A round friends play with the same customers in the same order.</summary>
public class GameChallenge
{
    public int Id { get; set; }
    public GameMode Mode { get; set; }
    [MaxLength(12)] public string Code { get; set; } = string.Empty;
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public long Seed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ApplicationUser User { get; set; } = null!;
    public ICollection<GameRun> Runs { get; set; } = [];
}

/// <summary>An announced winner and the free deliveries that came with the place.</summary>
public class GameWinner
{
    public int Id { get; set; }
    public DateTime Week { get; set; }
    public GameMode Mode { get; set; }
    public int Rank { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public int Score { get; set; }
    /// <summary>Orders with free delivery, GameSettings.EveryOrder, or GameSettings.NoPrize.</summary>
    public int Orders { get; set; }
    public int Used { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidUntil { get; set; }
    public ApplicationUser User { get; set; } = null!;
}

/// <summary>A customer app (APK) uploaded by an admin. The file itself is in App_Data/app.</summary>
public class AppRelease
{
    public int Id { get; set; }
    [MaxLength(60)] public string FileName { get; set; } = string.Empty;
    [MaxLength(40)] public string VersionName { get; set; } = string.Empty;
    public long VersionCode { get; set; }
    public long Size { get; set; }
    [MaxLength(64)] public string Sha256 { get; set; } = string.Empty;
    /// <summary>SHA-256 of the signing certificate: phones only update an app signed with the same key.</summary>
    [MaxLength(64)] public string Certificate { get; set; } = string.Empty;
    /// <summary>The one customers get.</summary>
    public bool Published { get; set; }
    public int Downloads { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
