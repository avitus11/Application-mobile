using System.Net;
using Microsoft.AspNetCore.SignalR;
using QuizParty.Server.Game;

namespace QuizParty.Server.Hubs;

/// <summary>
/// Point d'entrée temps réel. Les commandes animateur ne sont acceptées que depuis le PC qui fait tourner le serveur.
/// </summary>
public sealed class QuizHub(GameService game, IConfiguration config) : Hub
{
    // ---------- Animateur ----------

    public async Task<HostStateDto> HostConnect()
    {
        EnsureHost();
        await Groups.AddToGroupAsync(Context.ConnectionId, GameService.HostGroup);
        return game.GetHostState();
    }

    public Task CreateGame() => Host(game.CreateGame);
    public Task NextQuestion() => Host(game.NextQuestion);
    public Task StartTimer() => Host(game.StartTimer);
    public Task RevealAnswer() => Host(game.Reveal);
    public Task SetScoresVisible(bool visible) => Host(() => game.SetScoresVisible(visible));
    public Task RemovePlayer(string playerId) => Host(() => game.RemovePlayer(playerId));
    public Task FormTeams() => Host(game.FormTeams);
    public Task StartSynonyms() => Host(game.StartSynonyms);
    public Task SelectTurn(int teamNumber) => Host(() => game.SelectTurn(teamNumber));
    public Task BackToTeams() => Host(game.BackToTeams);
    public Task StartTurn() => Host(game.StartTurn);
    public Task WordFound(int wordSeq) => Host(() => game.WordFound(wordSeq));
    public Task WordPassed(int wordSeq) => Host(() => game.WordPassed(wordSeq));
    public Task StartFlags() => Host(game.StartFlags);
    public Task StartFlagsWarmup() => Host(game.StartFlagsWarmup);
    public Task StartFlagsRound() => Host(game.StartFlagsRound);
    public Task ShowFlagsResults() => Host(game.ShowFlagsResults);
    public Task StartChrono() => Host(game.StartChrono);
    public Task StartChronoWarmup() => Host(game.StartChronoWarmup);
    public Task StartChronoRound() => Host(game.StartChronoRound);
    public Task ShowChronoResults() => Host(game.ShowChronoResults);
    public Task EliminateChronoLoser(string? playerId) => Host(() => game.EliminateChronoLoser(playerId));
    public Task UpdateChronoSettings(ChronoSettings settings) => Host(() => game.UpdateChronoSettings(settings));
    public Task StartGeo() => Host(game.StartGeo);
    public Task StartGeoWarmup() => Host(game.StartGeoWarmup);
    public Task StartGeoRound() => Host(game.StartGeoRound);
    public Task ShowGeoResults() => Host(game.ShowGeoResults);
    public Task EliminateGeoLoser(string? playerId) => Host(() => game.EliminateGeoLoser(playerId));
    public Task UpdateGeoSettings(GeoSettings settings) => Host(() => game.UpdateGeoSettings(settings));
    public Task StartVoices() => Host(game.StartVoices);
    public Task StartVoicesWarmup() => Host(game.StartVoicesWarmup);
    public Task StartVoicesRound() => Host(game.StartVoicesRound);
    public Task VoicesExtractEnded() => Host(game.VoicesExtractEnded);
    public Task StartVoicesTimerNow() => Host(game.StartVoicesTimerNow);
    public Task ToggleVoiceAnswer(string playerId) => Host(() => game.ToggleVoiceAnswer(playerId));
    public Task ShowVoicesResults() => Host(game.ShowVoicesResults);
    public Task EliminateVoicesLoser(string? playerId) => Host(() => game.EliminateVoicesLoser(playerId));
    public Task UpdateVoicesSettings(VoicesSettings settings) => Host(() => game.UpdateVoicesSettings(settings));
    public Task UpdateFlagsSettings(FlagsSettings settings) => Host(() => game.UpdateFlagsSettings(settings));
    public Task ResetFlagsSettings() => Host(game.ResetFlagsSettings);
    public Task EliminateFlagsLoser() => Host(game.EliminateFlagsLoser);

    // ---------- Joueurs ----------

    public Task<JoinResult> Join(string code, string pseudo) => game.Join(Context.ConnectionId, code, pseudo);

    public Task<bool> Rejoin(string playerId) => game.Rejoin(Context.ConnectionId, playerId);

    public PlayerStateDto GetPlayerState() => game.GetPlayerState(Context.ConnectionId);

    public Task Answer(int choice) => Wrap(() => game.Answer(Context.ConnectionId, choice));

    /// <summary>Ordre proposé pour la Chronologie (indices des événements, du plus ancien au plus récent).</summary>
    public Task SubmitChronoOrder(int[] order) => Wrap(() => game.SubmitChronoOrder(Context.ConnectionId, order));

    /// <summary>Repère posé sur la carte pendant une manche de l'épreuve Géo.</summary>
    public Task PlaceGeoGuess(double lat, double lon) => Wrap(() => game.PlaceGeoGuess(Context.ConnectionId, lat, lon));

    /// <summary>Réponse tapée pendant un extrait de l'épreuve Voix.</summary>
    public Task SubmitVoiceAnswer(string text) => Wrap(() => game.SubmitVoiceAnswer(Context.ConnectionId, text));

    /// <summary>Coche / décoche un drapeau de la grille.</summary>
    public Task ToggleFlag(string code) => Wrap(() => game.ToggleFlag(Context.ConnectionId, code));

    /// <summary>Trouvé / Passer depuis le téléphone de celui qui fait deviner.</summary>
    public Task GiverWord(int wordSeq, bool found) => Wrap(() => game.PlayerWord(Context.ConnectionId, wordSeq, found));

    public override Task OnDisconnectedAsync(Exception? exception) => game.Disconnected(Context.ConnectionId);

    // ---------- Outils ----------

    private Task Host(Func<Task> action)
    {
        EnsureHost();
        return Wrap(action);
    }

    private static async Task Wrap(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (GameException ex)
        {
            // HubException : le message est transmis tel quel au navigateur.
            throw new HubException(ex.Message);
        }
    }

    private void EnsureHost()
    {
        if (config.GetValue("Quiz:AllowRemoteHost", false)) return;
        var ip = Context.GetHttpContext()?.Connection.RemoteIpAddress;
        if (ip is null || !IPAddress.IsLoopback(ip))
            throw new HubException("L'écran animateur ne s'ouvre que sur le PC qui fait tourner le serveur.");
    }
}
