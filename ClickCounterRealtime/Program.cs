using ClickCounterRealtime.Hubs;
using ClickCounterRealtime.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddSignalR();
builder.Services.AddSingleton<GoldState>();

// Nếu sau này chạy sau reverse proxy/ARR/nginx => cần forwarded headers để lấy đúng IP thật
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Cho phép nhận forwarded headers từ mọi proxy (môi trường nội bộ)
    // Nếu môi trường production chuẩn, nên giới hạn KnownProxies/KnownNetworks
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// IMPORTANT: đặt trước routing để RemoteIpAddress được populate đúng khi có X-Forwarded-For
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.MapRazorPages();
app.MapHub<ClickHub>("/clickHub");

// ===== Helpers =====
static string GetClientIp(HttpContext ctx)
{
    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // normalize IPv6-mapped IPv4: ::ffff:192.168.22.10 -> 192.168.22.10
    if (ip.StartsWith("::ffff:")) ip = ip.Substring(7);

    return ip;
}

// ===== APIs =====

// Lấy IP của máy hiện tại
app.MapGet("/api/me", (HttpContext http) =>
{
    var ip = GetClientIp(http);
    return Results.Ok(new { ip });
});

// Lấy state tổng + top 10
app.MapGet("/api/state", (GoldState state) =>
{
    return Results.Ok(new
    {
        totalGold = state.TotalGold,
        top = state.Top(10).Select(x => new { user = x.user, gold = x.gold })
    });
});

// Lấy achievements của IP hiện tại
app.MapGet("/api/achievements/me", (HttpContext http, GoldState state) =>
{
    var ip = GetClientIp(http);
    var list = state.GetAchievements(ip)
        .Select(x => new
        {
            id = x.ach.Id,
            title = x.ach.Title,
            need = x.ach.Need,
            description = x.ach.Description,
            unlocked = x.unlocked
        });

    return Results.Ok(new { ip, list });
});


// Click +1 gold (server tự lấy IP), broadcast realtime + achievements
app.MapPost("/api/click", async (
    HttpContext http,
    GoldState state,
    IHubContext<ClickHub> hub) =>
{
    var ip = GetClientIp(http);

    // +1 gold cho IP
    var ipGold = state.AddGold(ip, 1);

    // check unlock achievements
    var unlocked = state.CheckAndUnlock(ip, ipGold);

    // snapshot để broadcast cho tất cả
    var snapshot = new
    {
        totalGold = state.TotalGold,
        top = state.Top(10).Select(x => new { user = x.user, gold = x.gold }),
        last = new { ip, ipGold }
    };

    // ✅ broadcast update số liệu (UI count + top10)
    await hub.Clients.All.SendAsync("goldUpdated", snapshot);

    // ✅ chỉ broadcast achievement khi thật sự có cái mới
    if (unlocked.Count > 0)
    {
        await hub.Clients.All.SendAsync("achievementUnlocked", new
        {
            ip,
            ipGold,
            unlocked = unlocked.Select(a => new
            {
                id = a.Id,
                title = a.Title,
                need = a.Need,
                description = a.Description
            })
        });
    }

    return Results.Ok(new
    {
        snapshot,
        unlocked = unlocked.Select(a => new
        {
            id = a.Id,
            title = a.Title,
            need = a.Need,
            description = a.Description
        })
    });
});


app.Run();
