using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

public class GameRunRequest
{
    public GameMode Mode { get; set; }
    public uint Seed { get; set; }
    public int[] Log { get; set; } = [];
    public string? Challenge { get; set; }
}

/// <summary>What the game itself (wwwroot/game) asks the shop. It keeps working offline without any of this.</summary>
[Route("api/game")]
public class GameController(GameService game, IAntiforgery antiforgery, AppDbContext db) : Controller
{
    private string? Me => User.FindFirstValue(ClaimTypes.NameIdentifier);
    private bool IsAdmin => User.IsInRole("Admin");
    private ObjectResult No(string message, int status = StatusCodes.Status400BadRequest) => StatusCode(status, new { message });
    private bool Playable(GameSettings s, GameMode mode) => IsAdmin || (mode == GameMode.Shop ? s.ShopPlay : s.QuickPlay);
    private static object ToJson(GameChallenge c, List<GameScore> scores) => new { code = c.Code, mode = c.Mode, seed = c.Seed, by = c.User.FirstName, scores };

    /// <summary>A short address to share. The game's own files live under /game/.</summary>
    [HttpGet("/Game")]
    public IActionResult Index(string? c) => Redirect("/game/index.html" + (string.IsNullOrWhiteSpace(c) ? "" : "?c=" + Uri.EscapeDataString(c)));

    [HttpGet("state")]
    public async Task<IActionResult> State(string? c)
    {
        var (can, reason, s) = await game.AccessAsync(Me, IsAdmin);
        object? me = null;
        string? reward = null;
        if (Me is { } id)
        {
            var week = s.ShowBoard ? await game.RankAsync(GameMode.Quick, GameService.ThisWeek, id) : null;
            var shop = s.ShowBoard ? await game.RankAsync(GameMode.Shop, GameService.ThisWeek, id) : null;
            me = new { weekRank = week?.Rank, weekBest = week?.Score, shopRank = shop?.Rank, shopBest = shop?.Score };
            if (await game.ActivePrizeAsync(id) is { } prize) reward = $"مبروك! {GameService.PrizeLeft(prize)}.";
        }
        var challenge = can && (s.FriendsPlay || IsAdmin) ? await game.FindChallengeAsync(c) : null;
        var products = await db.Products.AsNoTracking().Include(p => p.Images).Where(p => p.IsActive && p.StockQuantity > 0)
            .OrderBy(p => Guid.NewGuid()).Take(3).ToListAsync();
        return Json(new
        {
            open = can, closedText = can ? null : reason, publicPlay = s.PublicPlay || IsAdmin, friendsPlay = s.FriendsPlay || IsAdmin, showBoard = s.ShowBoard,
            quick = s.QuickPlay || IsAdmin, shop = s.ShopPlay || IsAdmin, prizeMode = s.PrizeModeFor(GameService.ThisWeek),
            prizes = s.Rewards ? new[] { 1, 2, 3 }.Select(r => GameService.PrizeText(s.PrizeFor(r), s.RewardDays)) : [],
            me, reward, challenge = challenge == null ? null : ToJson(challenge, await game.ChallengeScoresAsync(challenge.Id, Me)),
            products = products.Select(p => new { p.Id, p.Name, Price = p.EffectivePrice.Money(), p.Unit, Image = p.PrimaryImage }),
            token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken
        });
    }

    [HttpGet("board")]
    public async Task<IActionResult> Board(string scope = "week", GameMode mode = GameMode.Quick)
    {
        if (!(await game.SettingsAsync()).ShowBoard) return No("الترتيب مقفول دلوقتي.", StatusCodes.Status403Forbidden);
        if (scope == "winners")
        {
            var last = await game.LastWinnersAsync(Me);
            return Json(new { rows = last, me = (GameScore?)null, mode = await game.LastWinnersModeAsync() });
        }
        var (rows, me) = await game.BoardAsync(mode, scope == "all" ? null : GameService.ThisWeek, Me);
        return Json(new { rows, me, mode });
    }

    [HttpPost("run"), Authorize, ValidateAntiForgeryToken, EnableRateLimiting("game"), RequestSizeLimit(400_000)]
    public async Task<IActionResult> Run([FromBody] GameRunRequest? request)
    {
        if (request?.Log == null) return No("الدور ده ما اتحسبش.");
        var (can, _, s) = await game.AccessAsync(Me, IsAdmin);
        if (!can) return No("اللعبة مقفولة دلوقتي، فالسكور ده ما اتحسبش.", StatusCodes.Status403Forbidden);

        if (!Playable(s, request.Mode)) return No("اللعبة دي مقفولة دلوقتي، فالسكور ما اتحسبش.", StatusCodes.Status403Forbidden);

        GameChallenge? challenge = null;
        if (!string.IsNullOrEmpty(request.Challenge))
        {
            if (!s.FriendsPlay && !IsAdmin) return No("تحدّي الصحاب مقفول دلوقتي.", StatusCodes.Status403Forbidden);
            challenge = await game.FindChallengeAsync(request.Challenge);
            if (challenge == null || challenge.Seed != request.Seed || challenge.Mode != request.Mode) return No("التحدّي ده مش موجود.", StatusCodes.Status404NotFound);
        }
        else if (!s.PublicPlay && !IsAdmin) return No("اللعب العام مقفول دلوقتي.", StatusCodes.Status403Forbidden);

        var (run, error) = await game.SubmitAsync(Me!, request.Mode, request.Seed, request.Log, challenge);
        if (run == null) return No(error ?? "الدور ده ما اتحسبش.");
        if (challenge != null) return Json(new { run.Score, scores = await game.ChallengeScoresAsync(challenge.Id, Me) });
        if (!s.ShowBoard) return Json(new { run.Score });
        var rank = await game.RankAsync(request.Mode, GameService.ThisWeek, Me!);
        return Json(new { run.Score, weekRank = rank?.Rank, weekBest = rank?.Score, toNext = rank?.ToNext });
    }

    [HttpPost("challenge"), Authorize, ValidateAntiForgeryToken, EnableRateLimiting("game"), RequestSizeLimit(400_000)]
    public async Task<IActionResult> Challenge([FromBody] GameRunRequest? request)
    {
        if (request?.Log == null) return No("الدور ده ما اتحسبش.");
        var (can, _, s) = await game.AccessAsync(Me, IsAdmin);
        if (!can || !Playable(s, request.Mode) || (!s.FriendsPlay && !IsAdmin)) return No("تحدّي الصحاب مقفول دلوقتي.", StatusCodes.Status403Forbidden);
        var (challenge, error) = await game.ChallengeAsync(Me!, request.Mode, request.Seed, request.Log);
        return challenge == null ? No(error!) : Json(new { challenge.Code });
    }

    [HttpGet("challenges"), Authorize]
    public async Task<IActionResult> Challenges()
    {
        var list = new List<object>();
        foreach (var c in await game.MyChallengesAsync(Me!)) list.Add(ToJson(c, await game.ChallengeScoresAsync(c.Id, Me)));
        return Json(list);
    }
}
