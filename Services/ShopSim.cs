namespace FruitStore.Services;

/// <summary>
/// The rules of running the shop for a week, identical to wwwroot/game/shopsim.js: whole numbers only, same order
/// of random draws. A week arrives as a seed and the player's moves, and the result is whatever this replay
/// ends with. Change both files together.
/// </summary>
public sealed class ShopSim
{
    public const int MaxMoves = 14_000;
    private const int Days = 7, Day = 2100, Fruits = 8, Start = 1500, StoreCap = 60, MaxTicks = 40_000;
    private const int Stop = 32, ActCode = 40, Pay = 41, Buy = 50, Return = 60, Up = 70, Down = 80, Upgrade = 90, OpenCode = 99;
    private const int Cart = 0, Fridge = 1, Helper = 2, Lights = 3, Shelves = 4, Shoes = 5, Wage = 80;
    private const int Normal = 0, Heat = 1, Match = 2, Rain = 3, Wedding = 4, Friday = 6;
    private static readonly int[] CostOf = [30, 15, 10, 35, 25, 28, 8, 14], Fair = [48, 26, 19, 56, 44, 46, 16, 26], Spoil = [25, 30, 8, 6, 50, 35, 4, 35];
    private static readonly int[] Levels = [80, 100, 120, 140, 160], Refuse = [0, 4, 22, 52, 80], Prices = [500, 650, 1100, 550, 450, 350], Notes = [20, 50, 100, 200];
    private static readonly int[][] Favour = [[], [6, 5], [2, 1], [], [0, 3], [2, 7], []];
    private static readonly int[] StandX = [-200, -200, -3400, -3400, 2900, -200, -3400, 2900], StandZ = [2100, 100, 2100, 100, 100, -1900, -1900, -1900];
    private static readonly int[] SpotX = [550, -550, -2750, -1650, 2750, 1650, -3850, 3850], Aisle = [-1800, 1350], Side = [0, 1, 0, 0, 1, 0, 0, 1];
    private static readonly int[] Point = [-1350, 950, -2250, -2250, 1750, -1350, -2250, 1750];
    private static readonly (int X, int Z)[] Spills = [(-1800, 1100), (1350, -900), (-1900, -900), (1300, 1100), (-1700, 3000), (0, 3200)];
    private static readonly int[] Cos = [1000, 981, 924, 831, 707, 556, 383, 195, 0, -195, -383, -556, -707, -831, -924, -981, -1000, -981, -924, -831, -707, -556, -383, -195, 0, 195, 383, 556, 707, 831, 924, 981];
    private static readonly (int X0, int Z0, int X1, int Z1)[] Walls =
        [.. StandX.Select((x, i) => (x - 750, StandZ[i] - 500, x + 750, StandZ[i] + 500)), (2100, 1500, 2800, 3100)];
    private const int BikeX = -3300, QueueX = 1650, QueueZ = 2300, QueueStep = 620;

    private enum State { Walk, Stand, Queue, Leave, Gone }
    private sealed class Deal { public int Kind, Total, Offer, Half, Change; public int[] List = []; }
    private sealed class Person
    {
        public readonly List<int[]> Want = [];
        public readonly int[] Got = new int[Fruits];
        public readonly List<(int X, int Z)> Path = [];
        public int At, X, Z = 4600, Aisle = -1, Side, Hold, Patience = 900;
        public State State;
        public Deal? Deal;
    }
    private sealed class PhoneOrder { public readonly int[] Need = new int[Fruits], Got = new int[Fruits]; public bool On; public int Left = 330, Total; }

    private readonly int[] _store = new int[Fruits], _stand = new int[Fruits], _level = [1, 1, 1, 1, 1, 1, 1, 1], _market = new int[Fruits], _bought = new int[Fruits];
    private readonly bool[] _has = new bool[6];
    private readonly List<Person> _people = [], _queue = [];
    private uint _r;
    private int _day, _event, _rating = 60, _x = 1350, _z = -2900, _dir = Stop, _busy, _hand = -1, _kg, _wait, _clock, _spill = -1, _spillAt, _dirt, _ringAt, _help;
    private bool _planning;
    private PhoneOrder? _order;

    public int Tick { get; private set; }
    public int Cash { get; private set; } = Start;
    public int Score { get; private set; }
    public int Served { get; private set; }
    /// <summary>Taps that did something, walking aside.</summary>
    public int Acts { get; private set; }
    public bool Over { get; private set; }

    private ShopSim(uint seed) { _r = seed; Morning(); }

    /// <summary>Replays a week to its end. Null when a move in it could not have happened or it never finished.</summary>
    public static ShopSim? Replay(uint seed, IReadOnlyList<int> log)
    {
        if (log.Count % 2 != 0 || log.Count > MaxMoves * 2) return null;
        var sim = new ShopSim(seed);
        var next = 0;
        while (true)
        {
            while (next < log.Count && log[next] == sim.Tick)
            {
                if (!sim.Act(log[next + 1])) return null;
                next += 2;
            }
            if (sim.Over) return next == log.Count ? sim : null;
            if (sim._planning || (next < log.Count && log[next] < sim.Tick)) return null;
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

    private int Open => Math.Min(Fruits, 4 + _day);
    private int Cap => _has[Shelves] ? 30 : 20;
    private int Load => _has[Cart] ? 20 : 10;
    private int Cost(int f) => CostOf[f] * _market[f] / 100;
    private int Price(int f) => Fair[f] * Levels[_level[f]] / 100;
    private bool Favoured(int f) => Favour[_event].Contains(f);
    private void Rate(int n) => _rating = Math.Clamp(_rating + n, 0, 100);
    private bool AtCounter => _x >= 2900 && _z is >= 1300 and <= 3300;
    private static bool Blocked(int x, int z) => x < -4200 || x > 4200 || z < -3450 || z > 4700
        || Walls.Any(w => x > w.X0 - 250 && x < w.X1 + 250 && z > w.Z0 - 250 && z < w.Z1 + 250);

    private void Morning()
    {
        _event = _day == 0 ? Normal : _day == Days - 1 ? Friday : Random(6);
        for (var f = 0; f < Fruits; f++) { _market[f] = 78 + Random(50); _bought[f] = 0; }
        _planning = true;
    }

    private void OpenShop()
    {
        _planning = false; _clock = 0; _wait = 110; _spill = -1; _dirt = 0; _order = null;
        _spillAt = _day > 0 ? 350 + Random(500) : 99999;
        _ringAt = _day > 0 ? 450 + Random(700) : 99999;
        _x = 1350; _z = -2900; _dir = Stop; _busy = 0; _help = 0;
    }

    private void Night()
    {
        if (_hand >= 0) { _store[_hand] += _kg; _hand = -1; _kg = 0; }
        for (var f = 0; f < Fruits; f++)
        {
            var r = Spoil[f];
            if (_event == Heat) r = r * 3 / 2;
            if (_has[Fridge]) r /= 2;
            _stand[f] -= _stand[f] * r / 100;
            _store[f] -= _store[f] * r / 200;
        }
        Cash -= 120 + 25 * _day + (_has[Helper] ? Wage : 0);
        _dir = Stop;
        if (Cash < 0 || _day == Days - 1) { Finish(); return; }
        _day++;
        Morning();
    }

    private void Finish()
    {
        Over = true;
        Score = Cash < 0 ? 0 : Math.Max(0, Cash - Start) + _rating * 5;
    }

    private void Step()
    {
        Tick++; _clock++;
        if (Tick >= MaxTicks) { Finish(); return; }
        Walk();
        if (_clock < Day && --_wait <= 0) Enter();
        foreach (var c in _people.ToArray()) Live(c);
        _people.RemoveAll(c => c.State == State.Gone);
        Counter(); Floor(); Phone();
        if (_clock >= Day && _people.Count == 0 && _order == null) Night();
    }

    private void Walk()
    {
        if (_busy > 0) { _busy--; return; }
        if (_dir == Stop) return;
        var v = _has[Shoes] ? 138 : 115;
        if (_hand >= 0) v = v * 9 / 10;
        int x = _x + v * Cos[_dir] / 1000, z = _z + v * Cos[(_dir + 24) % 32] / 1000;
        // Catching the corner of a stand slides around it instead of stopping dead.
        if (!Blocked(x, _z)) _x = x;
        else if (!Blocked(x, _z + 300) && !Blocked(_x, _z + 50)) _z += 50;
        else if (!Blocked(x, _z - 300) && !Blocked(_x, _z - 50)) _z -= 50;
        if (!Blocked(_x, z)) _z = z;
        else if (!Blocked(_x + 300, z) && !Blocked(_x + 50, _z)) _x += 50;
        else if (!Blocked(_x - 300, z) && !Blocked(_x - 50, _z)) _x -= 50;
    }

    private void Enter()
    {
        var pull = 40 + _rating;
        if (_has[Lights]) pull += 25;
        if (_event == Rain) pull -= 30;
        if (_event == Friday) pull += 40;
        if (_event == Match && _clock > 1050) pull += 60;
        _wait = Math.Max(34, (118 - 7 * _day) * 100 / Math.Max(30, pull));
        if (_people.Count >= 7) return;
        Random(8); // the customer's look
        int kinds = 1 + Random(Math.Min(3, 2 + _day / 3)), open = Open, sum = 0;
        for (var f = 0; f < open; f++) sum += Favoured(f) ? 25 : 10;
        var c = new Person();
        for (var k = 0; k < kinds; k++)
        {
            int n = Random(sum), f = 0;
            while (n >= (Favoured(f) ? 25 : 10)) { n -= Favoured(f) ? 25 : 10; f++; }
            var q = 1 + Random(3) + (_event == Wedding ? 1 : 0);
            if (c.Want.Find(w => w[0] == f) is { } had) had[1] += q; else c.Want.Add([f, q]);
        }
        c.Side = Random(2) == 1 ? 1 : -1;
        c.X = c.Side * 7000;
        _people.Add(c);
        Route(c);
    }

    private static void Route(Person c)
    {
        int f = c.Want[c.At][0], a = Side[f], z = StandZ[f];
        if (c.Aisle == a) c.Path.AddRange([(Aisle[a], c.Z), (Aisle[a], z), (Point[f], z)]);
        else if (c.Aisle >= 0) c.Path.AddRange([(Aisle[c.Aisle], c.Z), (Aisle[c.Aisle], 3300), (Aisle[a], 3300), (Aisle[a], z), (Point[f], z)]);
        else c.Path.AddRange([(Aisle[a], 4600), (Aisle[a], z), (Point[f], z)]);
        c.Aisle = a; c.State = State.Walk;
    }

    private void Leave(Person c)
    {
        c.Path.Clear();
        if (_queue.Remove(c))
        {
            Shift();
            c.Path.AddRange([(QueueX - 500, c.Z), (QueueX - 500, 4600)]);
        }
        else c.Path.AddRange([(Aisle[c.Aisle], c.Z), (Aisle[c.Aisle], 4600)]);
        c.Path.Add((c.Side * 7000, 4600));
        c.State = State.Leave;
    }

    private void Shift()
    {
        for (var i = 0; i < _queue.Count; i++)
        {
            var (path, p) = (_queue[i].Path, (QueueX, QueueZ + QueueStep * i));
            if (path.Count > 0) path[^1] = p; else path.Add(p);
        }
    }

    private void GiveBack(Person c)
    {
        for (var f = 0; f < Fruits; f++) { _store[f] += c.Got[f]; c.Got[f] = 0; }
    }

    private void Live(Person c)
    {
        if (c.Path.Count > 0)
        {
            var (x, z) = c.Path[0];
            if (c.X != x) c.X += Math.Clamp(x - c.X, -62, 62);
            else if (c.Z != z) c.Z += Math.Clamp(z - c.Z, -62, 62);
            if (c.X == x && c.Z == z) c.Path.RemoveAt(0);
            if (c.Path.Count > 0) return;
            if (c.State == State.Leave) { c.State = State.Gone; return; }
            if (c.State == State.Walk) { c.State = State.Stand; c.Hold = 0; }
        }
        if (c.State == State.Stand)
        {
            int f = c.Want[c.At][0], q = c.Want[c.At][1];
            c.Hold++;
            if (c.Hold == 14)
            {
                var no = Refuse[_level[f]] - (_rating - 60) / 4;
                if (Favoured(f)) no -= 15;
                if (Random(100) < no) { Rate(-1); Next(c); return; }
            }
            if (c.Hold < 24) return;
            if (_stand[f] >= q) { _stand[f] -= q; c.Got[f] += q; Next(c); }
            else if (c.Hold > 190)
            {
                c.Got[f] += _stand[f]; _stand[f] = 0;
                Rate(-2); Next(c);
            }
        }
        else if (c.State == State.Queue)
        {
            if (_queue[0] == c && c.Deal == null) Bargain(c);
            if (--c.Patience <= 0) { GiveBack(c); Rate(-4); Leave(c); }
        }
    }

    private void Next(Person c)
    {
        if (++c.At < c.Want.Count) { Route(c); return; }
        if (c.Got.All(n => n == 0)) { Leave(c); return; }
        _queue.Add(c); c.State = State.Queue;
        if (c.Aisle == 1) c.Path.Add((QueueX, c.Z));
        else c.Path.AddRange([(Aisle[0], c.Z), (Aisle[0], 3300), (QueueX, 3300)]);
        c.Path.Add((QueueX, QueueZ + QueueStep * (_queue.Count - 1)));
    }

    private void Bargain(Person c)
    {
        int total = 0; var dear = false;
        for (var f = 0; f < Fruits; f++) { total += c.Got[f] * Price(f); if (c.Got[f] > 0 && _level[f] > 1) dear = true; }
        var roll = Random(100);
        if (roll < (dear ? 38 : 20) && total >= 40)
        {
            var offer = total - Math.Max(5, total * (8 + Random(11)) / 100);
            c.Deal = new Deal { Kind = 2, Total = total, Offer = offer, Half = (total + offer) / 2 };
            return;
        }
        var note = Notes.FirstOrDefault(n => n >= total);
        if (note == 0) note = (total / 100 + 1) * 100;
        var change = note - total;
        if (roll > 72 || change == 0) { Random(2); c.Deal = new Deal { Total = total }; return; } // cash in full or by wallet
        var d = new[] { 5, 10, 10, 20 }[Random(4)];
        var list = new List<int> { change > d ? change - d : change + 2 * d, change + d };
        list.Insert(Random(3), change);
        c.Deal = new Deal { Kind = 1, Total = total, Change = change, List = [.. list] };
    }

    private void Counter()
    {
        var c = _queue.FirstOrDefault();
        if (!_has[Helper] || c?.Deal is not { } d || AtCounter) { _help = 0; return; }
        if (++_help >= 80) { _help = 0; Paid(c, d.Kind == 2 ? d.Offer : d.Total); }
    }

    private void Paid(Person c, int money)
    {
        Cash += money; Served++;
        Rate(c.Patience > 500 ? 2 : 1);
        Leave(c);
    }

    private void Floor()
    {
        if (_spill < 0) { if (_clock < Day && _clock >= _spillAt) { _spill = Random(Spills.Length); _dirt = 0; } }
        else if (++_dirt % 150 == 0) Rate(-1);
    }

    private void Phone()
    {
        if (_order is not { } o)
        {
            if (_clock != _ringAt) return;
            var can = Enumerable.Range(0, Open).Where(f => _stand[f] + _store[f] >= 8).ToList();
            if (can.Count == 0) return;
            o = new PhoneOrder(); var total = 0;
            for (var k = 0; k < 2 && can.Count > 0; k++)
            {
                var at = Random(can.Count); var f = can[at]; can.RemoveAt(at);
                var q = 2 + Random(3);
                o.Need[f] = q; total += q * Math.Max(Fair[f], Price(f));
            }
            o.Total = total * 5 / 4;
            _order = o;
        }
        else if (--o.Left <= 0)
        {
            for (var f = 0; f < Fruits; f++) _store[f] += o.Got[f];
            if (o.On) Rate(-4);
            _order = null;
        }
    }

    private bool Act(int code)
    {
        if (Over || !Apply(code)) return false;
        if (code > Stop) Acts++;
        return true;
    }

    private bool Apply(int code)
    {
        if (_planning) return Plan(code);
        if (code is >= 0 and <= Stop) { if (code == _dir) return false; _dir = code; return true; }
        if (code == ActCode) return Use();
        var i = code - Pay;
        if (i is < 0 or > 2 || _queue.FirstOrDefault() is not { Deal: { } d } c || !AtCounter) return false;
        var tip = c.Patience > 700 ? 3 : 0;
        if (d.Kind == 0) { if (i > 0) return false; Paid(c, d.Total + tip); }
        else if (d.Kind == 1)
        {
            var over = d.List[i] - d.Change;
            if (over < 0) { Rate(-3); Paid(c, d.Total); } else Paid(c, d.Total - over + (over > 0 ? 0 : tip));
        }
        else if (i == 0) { Rate(1); Paid(c, d.Offer); }
        else if (Random(100) < (i == 1 ? 74 : 45) + (_rating - 60) / 3) Paid(c, i == 1 ? d.Half : d.Total);
        else { GiveBack(c); Rate(-2); Leave(c); }
        return true;
    }

    /// <summary>What the one button does depends on where the player stands: the same order of checks as `can` in the game.</summary>
    private bool Use()
    {
        if (_busy > 0) return false;
        var o = _order;
        if (o is { On: true } && o.Need.SequenceEqual(o.Got) && Math.Abs(_x - BikeX) <= 1300 && _z >= 3600)
        {
            Cash += o.Total; Rate(4); _order = null;
            return true;
        }
        if (_spill >= 0 && Math.Abs(_x - Spills[_spill].X) <= 900 && Math.Abs(_z - Spills[_spill].Z) <= 900)
        {
            _spill = -1; _spillAt = _clock + 500 + Random(500); _busy = 18; Rate(1);
            return true;
        }
        if (o is { On: false } && AtCounter) { o.On = true; o.Left = 1350; return true; }
        var f = 0;
        if (_z <= -2850)
        {
            for (var i = 1; i < Fruits; i++) if (Math.Abs(_x - SpotX[i]) < Math.Abs(_x - SpotX[f])) f = i;
            if (_hand == f && (_kg >= Load || _store[f] == 0)) return Put();
            if ((_hand < 0 || _hand == f) && _store[f] > 0)
            {
                var n = Math.Min(Math.Min(10, _store[f]), Load - _kg);
                _store[f] -= n; _hand = f; _kg += n;
                return true;
            }
            return _hand >= 0 && Put();
        }
        f = -1; var near = 1 << 30;
        for (var i = 0; i < Fruits; i++)
        {
            int a = Math.Abs(_x - StandX[i]), b = Math.Abs(_z - StandZ[i]);
            if (a <= 1500 && b <= 1200 && a + b < near) { near = a + b; f = i; }
        }
        if (f < 0) return false;
        if (o is { On: true } && o.Got[f] < o.Need[f] && _stand[f] > 0)
        {
            var n = Math.Min(_stand[f], o.Need[f] - o.Got[f]);
            _stand[f] -= n; o.Got[f] += n;
            return true;
        }
        if (_hand != f || _stand[f] >= Cap) return false;
        var put = Math.Min(_kg, Cap - _stand[f]);
        _stand[f] += put; _kg -= put;
        if (_kg == 0) _hand = -1;
        return true;
    }

    private bool Put() { _store[_hand] += _kg; _hand = -1; _kg = 0; return true; }

    private bool Plan(int code)
    {
        if (code == OpenCode) { OpenShop(); return true; }
        if (code is < Buy or >= Upgrade + 6) return false;
        var f = code % 10;
        if (code >= Upgrade)
        {
            if (_has[f] || Cash < Prices[f]) return false;
            _has[f] = true; Cash -= Prices[f];
            return true;
        }
        if (f >= Open) return false;
        var crate = Cost(f) * 10;
        switch (code / 10 * 10)
        {
            case Buy:
                if (Cash < crate || _store[f] + 10 > StoreCap) return false;
                Cash -= crate; _store[f] += 10; _bought[f]++;
                return true;
            case Return:
                if (_bought[f] == 0) return false;
                Cash += crate; _store[f] -= 10; _bought[f]--;
                return true;
            case Up:
                if (_level[f] >= 4) return false;
                _level[f]++;
                return true;
            default:
                if (_level[f] == 0) return false;
                _level[f]--;
                return true;
        }
    }
}
