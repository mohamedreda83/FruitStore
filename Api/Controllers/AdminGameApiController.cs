using System.ComponentModel.DataAnnotations;
using FruitStore.Controllers;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Api.Controllers;

public record GameSettingsDto(bool Open, bool PublicPlay, bool FriendsPlay, bool ShowBoard, bool Rewards, string? ClosedMessage, int Prize1, int Prize2, int Prize3, int RewardDays,
    bool? QuickPlay = null, bool? ShopPlay = null, GameMode? PrizeMode = null, GameMode? PrizeModeNow = null);
public record GamePlayerDto(string UserId, string Name, string? Email, bool? Allowed);
public record GameWeekDto(string Week, string Name, List<GameEntry> Top, GameMode Mode);
public record GameWinnerDto(string WeekName, int Rank, string Name, int Score, string? Prize, int Used, DateTime ValidUntil, GameMode Mode);
public record GameOverviewDto(GameSettingsDto Settings, List<GameWeekDto> Waiting, GameWeekDto Current, GameWeekDto Other, int Players, int Rounds, List<GameWinnerDto> Winners, List<GamePlayerDto> Rules);

public class GameWeekRequest
{
    [Required] public DateTime? Week { get; set; }
    public string? UserId { get; set; }
}

public class GameAccessRequest
{
    [Required] public string UserId { get; set; } = string.Empty;
    /// <summary>true: always in; false: kept out; null: like everyone else.</summary>
    public bool? Allowed { get; set; }
}

/// <summary>The game's controls for the admin app; the same rules as the web admin.</summary>
[Route("api/admin/game")]
public class AdminGameApiController(GameService game) : AdminApiControllerBase
{
    private static GameSettingsDto ToDto(GameSettings s) => new(s.Open, s.PublicPlay, s.FriendsPlay, s.ShowBoard, s.Rewards, s.ClosedMessage, s.Prize1, s.Prize2, s.Prize3, s.RewardDays,
        s.QuickPlay, s.ShopPlay, s.PrizeMode, s.PrizeModeFor(GameService.ThisWeek));
    private async Task<GameWeekDto> WeekAsync(DateTime week, GameMode mode, int count) => new(week.ToString("yyyy-MM-dd"), GameService.WeekName(week), await game.EntriesAsync(week, mode, count), mode);

    [HttpGet]
    public async Task<GameOverviewDto> Get()
    {
        var settings = await game.SettingsAsync();
        var now = settings.PrizeModeFor(GameService.ThisWeek);
        var waiting = new List<GameWeekDto>();
        foreach (var week in await game.WaitingWeeksAsync()) waiting.Add(await WeekAsync(week, settings.PrizeModeFor(week), 6));
        var (players, rounds) = await game.WeekCountsAsync(GameService.ThisWeek);
        return new(ToDto(settings), waiting, await WeekAsync(GameService.ThisWeek, now, 20), await WeekAsync(GameService.ThisWeek, now == GameMode.Quick ? GameMode.Shop : GameMode.Quick, 20), players, rounds,
            (await game.WinnersAsync()).Select(w => new GameWinnerDto(GameService.WeekName(w.Week), w.Rank, $"{w.User.FirstName} {w.User.LastName}".Trim(), w.Score,
                GameService.PrizeText(w.Orders, GameService.Days(w)), w.Used, DateTime.SpecifyKind(w.ValidUntil, DateTimeKind.Utc), w.Mode)).ToList(),
            (await game.RulesAsync()).Select(r => new GamePlayerDto(r.UserId, $"{r.User.FirstName} {r.User.LastName}".Trim(), r.User.Email, r.Allowed)).ToList());
    }

    [HttpPut("settings")]
    public async Task<GameSettingsDto> Save([FromBody] GameSettingsDto s)
    {
        var now = await game.SettingsAsync(); // an app from before the second game doesn't send its switches
        return ToDto(await AdminGameController.SaveAsync(game, new GameSettings
        {
            Open = s.Open, PublicPlay = s.PublicPlay, FriendsPlay = s.FriendsPlay, ShowBoard = s.ShowBoard, Rewards = s.Rewards,
            QuickPlay = s.QuickPlay ?? now.QuickPlay, ShopPlay = s.ShopPlay ?? now.ShopPlay, PrizeMode = s.PrizeMode ?? now.PrizeMode,
            ClosedMessage = s.ClosedMessage, Prize1 = s.Prize1, Prize2 = s.Prize2, Prize3 = s.Prize3, RewardDays = s.RewardDays
        }));
    }

    [HttpPost("announce")]
    public async Task<IActionResult> Announce([FromBody] GameWeekRequest r) =>
        await game.AnnounceAsync(r.Week!.Value) is { } error ? Problem(title: error, statusCode: StatusCodes.Status409Conflict) : NoContent();

    [HttpPost("exclude")]
    public async Task<IActionResult> Exclude([FromBody] GameWeekRequest r) =>
        r.UserId != null && await game.ExcludeAsync(r.UserId, r.Week!.Value.Date) > 0 ? NoContent() : NotFound();

    [HttpGet("players")]
    public async Task<List<GamePlayerDto>> Players([FromQuery] string? search)
    {
        var rules = (await game.RulesAsync()).ToDictionary(r => r.UserId, r => r.Allowed);
        return (await game.FindPlayersAsync(search)).Select(u => new GamePlayerDto(u.Id, $"{u.FirstName} {u.LastName}".Trim(), u.Email, rules.TryGetValue(u.Id, out var a) ? a : null)).ToList();
    }

    [HttpPut("access")]
    public async Task<IActionResult> Access([FromBody] GameAccessRequest r) => await game.SetAccessAsync(r.UserId, r.Allowed) ? NoContent() : NotFound();
}
