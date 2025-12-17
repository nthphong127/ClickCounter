namespace ClickCounterRealtime.Models;

public class GoldPersistState
{
    public long TotalGold { get; set; }

    public Dictionary<string, GoldPersistUser> Users { get; set; } = new();
}

public class GoldPersistUser
{
    public long Gold { get; set; }
    public List<string> Achievements { get; set; } = new();
}
