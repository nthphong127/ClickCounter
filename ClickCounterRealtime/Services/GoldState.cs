using System.Collections.Concurrent;

namespace ClickCounterRealtime.Services;

public class GoldState
{
    private long _totalGold = 0;

    private readonly ConcurrentDictionary<string, long> _byUser = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _achByUser = new();

    // Define achievements (id, title, requiredGold)
    private static readonly (string id, string title, long need)[] AchList = new[]
    {
    // ===== Khởi động (rất dày) =====
    ("first",     "🥉 First click",                         1L),
    ("five",      "🟢 5 click",                              5L),
    ("ten",       "🥈 10 click - Khởi động",                10L),
    ("twenty",    "🟡 20 click",                            20L),
    ("fifty",     "🥇 50 click - Nghiện click",             50L),
    ("hundred",   "🏆 100 click - Trùm click",             100L),

    // ===== Early game =====
    ("twohund",   "🔵 200 click",                          200L),
    ("fivehund",  "💎 500 click",                          500L),
    ("sevenhund", "🧩 750 click",                          750L),
    ("thousand",  "👑 1.000 click - Vua vàng",           1_000L),

    // ===== Mid game (dày vừa) =====
    ("twok",      "⚔️ 2.000 click",                      2_000L),
    ("threek",    "🔥 3.000 click",                      3_000L),
    ("fivek",     "🔥 5.000 click - Máy click",          5_000L),
    ("sevenk",    "⚡ 7.500 click",                      7_500L),
    ("tenk",      "🚀 10.000 click - Siêu nhân",        10_000L),

    ("fifteenk",  "🧠 15.000 click",                    15_000L),
    ("twentyk",   "🧠 20.000 click - Não thép",         20_000L),
    ("twentyfivek","🎯 25.000 click",                   25_000L),

    // ===== Cao thủ =====
    ("thirtyk",   "⚡ 30.000 click",                     30_000L),
    ("fortyk",    "⚡ 40.000 click",                     40_000L),
    ("fiftyk",    "⚡ 50.000 click - Thần tốc",          50_000L),

    ("seventyk",  "🌪️ 70.000 click",                    70_000L),
    ("hundredk",  "🌌 100.000 click - Huyền thoại",    100_000L),

    // ===== End game =====
    ("onefiftyk", "🌠 150.000 click",                  150_000L),
    ("twohundk",  "🌠 200.000 click",                  200_000L),
    ("twofiftyk", "💥 250.000 click",                  250_000L),
    ("threehundk","💥 300.000 click",                  300_000L),
    ("fourhundk", "💥 400.000 click",                  400_000L),
    ("fivehundk", "💥 500.000 click - Phá giới hạn",   500_000L),

    ("sevenhundk","🪐 750.000 click",                  750_000L),
    ("million",   "👑 1.000.000 click - THẦN CLICK", 1_000_000L),
};



    public long TotalGold => Interlocked.Read(ref _totalGold);

    public long AddGold(string user, long amount = 1)
    {
        if (string.IsNullOrWhiteSpace(user)) user = "unknown";
        Interlocked.Add(ref _totalGold, amount);
        return _byUser.AddOrUpdate(user, amount, (_, old) => old + amount);
    }

    public IReadOnlyList<(string user, long gold)> Top(int n = 10)
        => _byUser.OrderByDescending(kv => kv.Value)
                  .Take(n)
                  .Select(kv => (kv.Key, kv.Value))
                  .ToList();

    public IReadOnlyList<(string id, string title, long need)> AllAchievements()
        => AchList.ToList();

    public IReadOnlyList<(string id, string title, long need, bool unlocked)> GetAchievements(string user)
    {
        user = string.IsNullOrWhiteSpace(user) ? "unknown" : user;
        var set = _achByUser.GetOrAdd(user, _ => new ConcurrentDictionary<string, byte>());

        return AchList.Select(a => (a.id, a.title, a.need, set.ContainsKey(a.id))).ToList();
    }

    // Return newly unlocked achievements (can be multiple if user jumps)
    public IReadOnlyList<(string id, string title, long need)> CheckAndUnlock(string user, long userGold)
    {
        user = string.IsNullOrWhiteSpace(user) ? "unknown" : user;
        var set = _achByUser.GetOrAdd(user, _ => new ConcurrentDictionary<string, byte>());

        var newly = new List<(string id, string title, long need)>();
        foreach (var a in AchList)
        {
            if (userGold >= a.need && set.TryAdd(a.id, 1))
                newly.Add(a);
        }
        return newly;
    }
}
