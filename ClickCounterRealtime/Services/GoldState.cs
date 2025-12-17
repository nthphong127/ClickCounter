using System.Collections.Concurrent;
using System.Text.Json;
using ClickCounterRealtime.Models;

namespace ClickCounterRealtime.Services;

public class GoldState
{
    private long _totalGold = 0;

    private readonly ConcurrentDictionary<string, long> _byUser = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _achByUser = new();
    private readonly string _statePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);
    private readonly List<Achievement> _achievements;
    private int _saveScheduled = 0;
    public GoldState(IWebHostEnvironment env)
    {
        var achPath = Path.Combine(env.ContentRootPath, "Data", "achievements.json");
        var json = File.ReadAllText(achPath);

        _achievements = JsonSerializer.Deserialize<List<Achievement>>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!
            .OrderBy(a => a.Need)
            .ToList();

        _statePath = Path.Combine(env.ContentRootPath, "Data", "state.json");

        LoadState(); // 👈 QUAN TRỌNG
    }
 

    private void ScheduleSave()
    {
        // chỉ cho phép 1 save task được lên lịch tại 1 thời điểm
        if (Interlocked.Exchange(ref _saveScheduled, 1) == 1) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(300); // gom nhiều click trong 300ms
                await SaveStateAsync();
            }
            finally
            {
                Interlocked.Exchange(ref _saveScheduled, 0);
            }
        });
    }

    private void LoadState()
    {
        if (!File.Exists(_statePath)) return;

        var json = File.ReadAllText(_statePath);
        var data = JsonSerializer.Deserialize<GoldPersistState>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (data == null) return;

        Interlocked.Exchange(ref _totalGold, data.TotalGold);

        foreach (var (user, u) in data.Users)
        {
            _byUser[user] = u.Gold;

            var set = new ConcurrentDictionary<string, byte>();
            foreach (var a in u.Achievements)
                set.TryAdd(a, 1);

            _achByUser[user] = set;
        }
    }
    private async Task SaveStateAsync()
    {
        await _fileLock.WaitAsync();
        try
        {
            var data = new GoldPersistState
            {
                TotalGold = TotalGold,
                Users = _byUser.ToDictionary(
                    kv => kv.Key,
                    kv => new GoldPersistUser
                    {
                        Gold = kv.Value,
                        Achievements = _achByUser.TryGetValue(kv.Key, out var set)
                            ? set.Keys.ToList()
                            : new List<string>()
                    })
            };

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });

            // an toàn hơn: ghi file temp rồi replace (tránh JSON hỏng nếu crash giữa chừng)
            var tmp = _statePath + ".tmp";
            await File.WriteAllTextAsync(tmp, json);
            File.Copy(tmp, _statePath, true);
            File.Delete(tmp);
        }
        finally
        {
            _fileLock.Release();
        }
    }



    public long TotalGold => Interlocked.Read(ref _totalGold);

    public long AddGold(string user, long amount = 1)
    {
        if (string.IsNullOrWhiteSpace(user)) user = "unknown";

        Interlocked.Add(ref _totalGold, amount);
        var val = _byUser.AddOrUpdate(user, amount, (_, old) => old + amount);

        _ = SaveStateAsync(); // fire & forget

        return val;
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
            {
                newly.Add(a);
                _ = SaveStateAsync();
            }

        }
        return newly;
    }
}
