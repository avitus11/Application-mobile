using QuizParty.Server.Game;
using QuizParty.Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

var port = builder.Configuration.GetValue("Quiz:Port", 5000);
// Écoute sur toutes les cartes réseau : les téléphones du Wi-Fi de la maison peuvent se connecter.
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddSignalR();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LanAddress>();
builder.Services.AddSingleton<GameService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHub<QuizHub>("/hub");

// Images de la Chronologie : désignées par leur numéro dans la manche en cours, jamais par leur nom de fichier.
app.MapGet("/api/chrono/image", (int i, GameService game) =>
{
    var path = game.ChronoImagePath(i);
    if (path is null) return Results.NotFound();
    var contentType = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".svg" => "image/svg+xml",
        ".avif" => "image/avif",
        _ => "application/octet-stream",
    };
    return Results.File(path, contentType);
});

// Extrait audio de l'épreuve Voix : servi uniquement au PC animateur (les téléphones ne peuvent pas
// le télécharger, et le nom du fichier n'est jamais envoyé : il pourrait trahir la réponse).
app.MapGet("/api/voix/audio", (HttpContext http, GameService game, IConfiguration config) =>
{
    var ip = http.Connection.RemoteIpAddress;
    if (!config.GetValue("Quiz:AllowRemoteHost", false) && (ip is null || !System.Net.IPAddress.IsLoopback(ip)))
        return Results.StatusCode(StatusCodes.Status403Forbidden);

    var path = game.CurrentAudioPath();
    if (path is null) return Results.NotFound();

    var contentType = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mp3" => "audio/mpeg",
        ".m4a" or ".aac" => "audio/mp4",
        ".wav" => "audio/wav",
        ".ogg" or ".opus" => "audio/ogg",
        ".webm" => "audio/webm",
        _ => "application/octet-stream",
    };
    http.Response.Headers.CacheControl = "no-store";
    return Results.File(path, contentType, enableRangeProcessing: true);
});
app.MapFallbackToFile("index.html");

app.Lifetime.ApplicationStarted.Register(() =>
{
    var lan = app.Services.GetRequiredService<LanAddress>();
    Console.WriteLine();
    Console.WriteLine("  Quiz Party est lancé !");
    Console.WriteLine($"  Écran animateur (sur ce PC) : http://localhost:{port}/host");
    Console.WriteLine($"  Joueurs (même Wi-Fi)         : {lan.BaseUrl}/play");
    Console.WriteLine();
});

app.Run();
