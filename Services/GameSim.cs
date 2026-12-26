namespace FruitStore.Services;

/// <summary>
/// The game's rules, identical to wwwroot/game/sim.js: whole numbers only, same order of random draws.
/// A run arrives as a seed and the player's taps, and the score is whatever this replay ends with,
/// so a made-up score can't be sent. Change both files together.
/// </summary>
public sealed class GameSim(uint seed)
{
    public const int MaxTaps = 12_000, MaxTicks = 30 * 60 * 60;
    private const int Fruits = 8, Serve = 8, Undo = 11, Tea = 12;
    private static readonly int[] Seats = [1, 0, 2];

    private sealed class Customer { public required int[] Want; public int Total, Max, Left, Enter; public bool Vip; }

    private readonly Customer?[] _seats = new Customer?[3];
    private readonly List<int> _bag = [];
    private uint _r = seed;
    private int _wait = 20, _last = -9, _tea = 1, _lives = 3, _combo;

    public int Tick { get; private set; }
    public int Score { get; private set; }
    public int Served { get; private set; }
    public bool Over { get; private set; }

    /// <summary>Replays a run to its end. Null when a tap in it could not have happened.</summary>
    public static GameSim? Replay(uint seed, IReadOnlyList<int> log)
    {
        if (log.Count % 2 != 0 || log.Count > MaxTaps * 2) return null;
        var sim = new GameSim(seed);
        var next = 0;
        while (true)
        {
            while (next < log.Count && log[next] == sim.Tick)
            {
                if (!sim.Act(log[next + 1])) return null;
                next += 2;
            }
            if (sim.Over || sim.Tick >= MaxTicks) return next == log.Count ? sim : null;
            if (next < log.Count && log[next] < sim.Tick) return null;
            sim.Step();
        }
    }

    private int Random(int n)
    {
        unchecked
        {
            _r += 0x6D2B79F5;
            var t = _r;
            t = (t ^ (t >> 15)) * (t | 1);
            t ^= t + (t ^ (t >> 7)) * (t | 61);
            return (int)((t ^ (t >> 14)) % (uint)n);
        }
    }

    private int Level => Served / 5;
    private int Open => Math.Min(Fruits, 4 + Level / 2);

    private void Step()
    {
        Tick++;
        var busy = 0;
        for (var i = 0; i < 3; i++)
        {
            if (_seats[i] is not { } c) continue;
            if (c.Enter > 0) { c.Enter--; busy++; continue; }
            if (--c.Left > 0) { busy++; continue; }
            Leave(i);
            if (Over) return;
        }
        var l = Level;
        if (busy < (l >= 3 ? 3 : l >= 1 ? 2 : 1) && --_wait <= 0) Spawn(l);
    }

    private void Leave(int i)
    {
        _seats[i] = null; _combo = 0;
        if (--_lives <= 0) Over = true;
    }

    private void Spawn(int l)
    {
        var i = Seats.First(s => _seats[s] == null);
        Random(8); // the customer's look
        var vip = l >= 1 && Random(8) == 0;
        int kinds = 1 + Random(Math.Min(3, 1 + l / 2)), most = Math.Min(4, 2 + l / 3), open = Open, total = 0;
        var want = new int[Fruits];
        for (var k = 0; k < kinds; k++) { int f = Random(open), q = 1 + Random(most); want[f] += q; total += q; }
        var max = Math.Max(90, 600 - 27 * l) + total * Math.Max(12, 40 - l);
        if (vip) max = max * 3 / 4;
        _seats[i] = new Customer { Want = want, Total = total, Max = max, Left = max, Enter = 30, Vip = vip };
        _wait = Math.Max(12, 70 - 6 * l);
    }

    private bool Act(int code)
    {
        if (Over || Tick - _last < 2 || !Apply(code)) return false;
        _last = Tick;
        return true;
    }

    private bool Apply(int code)
    {
        if (code is >= 0 and < Fruits)
        {
            if (code >= Open || _bag.Count >= 12) return false;
            _bag.Add(code);
            return true;
        }
        if (code == Undo)
        {
            if (_bag.Count == 0) return false;
            _bag.RemoveAt(_bag.Count - 1);
            return true;
        }
        if (code == Tea)
        {
            if (_tea <= 0) return false;
            _tea--;
            foreach (var s in _seats) if (s != null) s.Left = Math.Min(s.Max, s.Left + s.Max * 2 / 5);
            return true;
        }
        var i = code - Serve;
        if (i is < 0 or > 2 || _seats[i] is not { Enter: 0 } c || _bag.Count == 0) return false;
        var have = new int[Fruits];
        foreach (var f in _bag) have[f]++;
        if (!have.SequenceEqual(c.Want))
        {
            _combo = 0; c.Left -= c.Max / 5;
            if (c.Left <= 0) Leave(i);
            return true;
        }
        Score += (10 * c.Total + 20 * c.Left / c.Max) * (1 + Math.Min(4, _combo / 3)) * (c.Vip ? 2 : 1);
        Served++; _combo++;
        if (Served % 8 == 0) _tea = Math.Min(2, _tea + 1);
        _seats[i] = null; _bag.Clear();
        return true;
    }
}
