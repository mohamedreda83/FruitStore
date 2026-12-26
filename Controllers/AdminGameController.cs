using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Controllers;

public class AdminGameViewModel
{
    public required GameSettings Settings { get; init; }
    public required List<(DateTime Week, GameMode Mode, List<GameEntry> Top)> Waiting { get; init; }
    /// <summary>This week's board of each game, the one with the prizes first.</summary>
    public required List<(GameMode Mode, List<GameEntry> Top)> Current { get; init; }
    public required (int Players, int Rounds) Counts { get; init; }
    public required List<GameWinner> Winners { get; init; }
    public required List<GameAccess> Rules { get; init; }
    public required List<ApplicationUser> Found { get; init; }
    public string? Search { get; init; }
}

/// <summary>Everything the admin controls in the game.</summary>
[Authorize(Roles = "Admin"), Route("Admin/Game")]
public class AdminGameController(GameService game) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? search)
    {
        var waiting = new List<(DateTime, GameMode, List<GameEntry>)>();
        var settings = await game.SettingsAsync();
        foreach (var week in await game.WaitingWeeksAsync()) waiting.Add((week, settings.PrizeModeFor(week), await game.EntriesAsync(week, settings.PrizeModeFor(week), 6)));
        var current = new List<(GameMode, List<GameEntry>)>();
        foreach (var mode in Enum.GetValues<GameMode>().OrderBy(m => m != settings.PrizeModeFor(GameService.ThisWeek))) current.Add((mode, await game.EntriesAsync(GameService.ThisWeek, mode)));
        return View(new AdminGameViewModel
        {
            Settings = settings, Waiting = waiting,
            Current = current, Counts = await game.WeekCountsAsync(GameService.ThisWeek),
            Winners = await game.WinnersAsync(), Rules = await game.RulesAsync(), Found = await game.FindPlayersAsync(search), Search = search
        });
    }

    [HttpPost("Settings"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(bool open, bool publicPlay, bool friendsPlay, bool showBoard, bool rewards, bool quickPlay, bool shopPlay, GameMode prizeMode, string? closedMessage, int prize1, int prize2, int prize3, int rewardDays)
    {
        await SaveAsync(game, new GameSettings
        {
            Open = open, PublicPlay = publicPlay, FriendsPlay = friendsPlay, ShowBoard = showBoard, Rewards = rewards,
            QuickPlay = quickPlay, ShopPlay = shopPlay, PrizeMode = prizeMode, ClosedMessage = closedMessage, Prize1 = prize1, Prize2 = prize2, Prize3 = prize3, RewardDays = rewardDays
        });
        return Done("إعدادات اللعبة اتحفظت.");
    }

    /// <summary>Shared with the admin app's API.</summary>
    public static async Task<GameSettings> SaveAsync(GameService game, GameSettings from)
    {
        var s = await game.SettingsAsync();
        (s.Open, s.PublicPlay, s.FriendsPlay, s.ShowBoard, s.Rewards) = (from.Open, from.PublicPlay, from.FriendsPlay, from.ShowBoard, from.Rewards);
        (s.QuickPlay, s.ShopPlay) = (from.QuickPlay, from.ShopPlay);
        if (Enum.IsDefined(from.PrizeMode)) await game.SetPrizeModeAsync(s, from.PrizeMode);
        var message = from.ClosedMessage?.Trim();
        s.ClosedMessage = string.IsNullOrEmpty(message) ? null : message[..Math.Min(200, message.Length)];
        (s.Prize1, s.Prize2, s.Prize3) = (Math.Clamp(from.Prize1, -1, 50), Math.Clamp(from.Prize2, -1, 50), Math.Clamp(from.Prize3, -1, 50));
        s.RewardDays = Math.Clamp(from.RewardDays, 1, 60);
        await game.SaveAsync();
        return s;
    }

    [HttpPost("Announce"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Announce(DateTime week)
    {
        if (await game.AnnounceAsync(week) is { } error) TempData["Error"] = error;
        else TempData["Success"] = "الفايزين اتعلنوا، وجوايزهم اتفعّلت على حساباتهم.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Exclude"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Exclude(string userId, DateTime week)
    {
        await game.ExcludeAsync(userId, week.Date);
        return Done("سكور اللاعب ده اتشال من ترتيب الأسبوع.");
    }

    [HttpPost("Access"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Access(string userId, bool? allowed)
    {
        if (!await game.SetAccessAsync(userId, allowed)) return NotFound();
        return Done(allowed switch { true => "اللاعب ده يقدر يلعب حتى لو اللعبة مقفولة.", false => "اللعبة اتقفلت على اللاعب ده.", _ => "اللاعب رجع زي باقي الناس." });
    }

    private RedirectToActionResult Done(string text)
    {
        TempData["Success"] = text;
        return RedirectToAction(nameof(Index));
    }
}
