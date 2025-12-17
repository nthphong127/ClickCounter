using System.Collections.Concurrent;
using System.Text.Json;
using ClickCounterRealtime.Models;

namespace ClickCounterRealtime.Services;

public class GoldState
{
    private long _totalGold = 0;

    private readonly ConcurrentDictionary<string, long> _byUser = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _achByUser = new();

    private readonly List<Achievement> _achievements;

    public GoldState(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "achievements.json");
        var json = File.ReadAllText(path);

        var opt = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true // <<< FIX: json lowercase vẫn map được
        };

        _achievements = (JsonSerializer.Deserialize<List<Achievement>>(json, opt) ?? new List<Achievement>())
            .OrderBy(a => a.Need)
            .ToList();
    }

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

    public IReadOnlyList<(Achievement ach, bool unlocked)> GetAchievements(string user)
    {
        user = string.IsNullOrWhiteSpace(user) ? "unknown" : user;
        var set = _achByUser.GetOrAdd(user, _ => new ConcurrentDictionary<string, byte>());

        return _achievements
            .Select(a => (a, set.ContainsKey(a.Id)))
            .ToList();
    }

    public IReadOnlyList<Achievement> CheckAndUnlock(string user, long userGold)
    {
        user = string.IsNullOrWhiteSpace(user) ? "unknown" : user;
        var set = _achByUser.GetOrAdd(user, _ => new ConcurrentDictionary<string, byte>());

        var newly = new List<Achievement>();
        foreach (var a in _achievements)
        {
            if (userGold >= a.Need && set.TryAdd(a.Id, 1))
                newly.Add(a);
        }
        return newly;
    }
}
