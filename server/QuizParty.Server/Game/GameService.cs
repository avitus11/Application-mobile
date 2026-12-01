using System.Security.Cryptography;
using Microsoft.AspNetCore.SignalR;
using QuizParty.Server.Hubs;

namespace QuizParty.Server.Game;

/// <summary>
/// Partie unique en mémoire : verrou, chrono et diffusion de l'état aux écrans connectés.
/// </summary>
public sealed class GameService(
    IHubContext<QuizHub> hub,
    IConfiguration config,
    IWebHostEnvironment env,
    LanAddress lan,
    TimeProvider clock,
    ILogger<GameService> logger)
{
    public const string HostGroup = "host";
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // sans I ni O

    private readonly Lock _lock = new();
    private readonly Dictionary<string, string> _playerByConnection = [];
    private GameState? _game;
    private string? _contentTitle;
    private string? _contentError;
    private DateTimeOffset? _timerEndsAt;
    private int _timerDurationMs;
    private int _timerToken;

    /// <summary>Durée du chrono, identique pour toutes les questions (15 s par défaut).</summary>
    private int TimerSeconds => config.GetValue("Quiz:TimerSeconds", 15);

    /// <summary>Durée d'un tour de Synonymes (45 s par défaut).</summary>
    private int SynonymsSeconds => config.GetValue("Quiz:SynonymsSeconds", 45);

    private int FlagsCountdownSeconds => config.GetValue("Quiz:FlagsCountdownSeconds", 3);

    /// <summary>Règles de départ de l'épreuve des drapeaux (appsettings.json), modifiables ensuite depuis l'écran animateur.</summary>
    private FlagsSettings DefaultFlagsSettings => new(
        FlagSeconds: config.GetValue("Quiz:FlagSeconds", 1.0),
        PickSeconds: config.GetValue("Quiz:FlagsPickSeconds", 60));

    private string GeoPath =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:GeoPath"] ?? "../../content/villes.json"));

    public string ChronoImageFolder =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:ChronoImageFolder"] ?? "../../content/chronologie"));

    private string ChronoPath =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:ChronoPath"] ?? "../../content/chronologie.json"));

    private string VoicesJsonPath =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:VoicesPath"] ?? "../../content/voix.json"));

    public string VoicesAudioFolder =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:VoicesAudioFolder"] ?? "../../content/voix"));

    private string ContentPath =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:QcmPath"] ?? "../../content/qcm.json"));

    private string SynonymsPath =>
        Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Quiz:SynonymsPath"] ?? "../../content/synonymes.json"));

    // ---------- Hôte ----------

    public async Task CreateGame()
    {
        lock (_lock)
        {
            try
            {
                var content = QcmContent.Load(ContentPath);
                var words = SynonymsContent.Load(SynonymsPath);
                _game = new GameState(NewCode(), content.Questions, words, flagsSettings: DefaultFlagsSettings);
                _contentTitle = content.Title;
                _contentError = null;
                logger.LogInformation("Nouvelle partie {Code} : {Count} questions, {Words} mots",
                    _game.Code, content.Questions.Count, words.Count);
            }
            catch (QcmContentException ex)
            {
                _game = null;
                _contentError = ex.Message;
                logger.LogWarning("Questions invalides : {Error}", ex.Message);
            }
            _playerByConnection.Clear();
            CancelTimer();
        }
        await Broadcast();
    }

    public Task NextQuestion() => Mutate(g =>
    {
        CancelTimer();
        g.NextQuestion();
    });

    public Task StartTimer() => Mutate(g =>
    {
        if (g.Phase != Phase.Question || g.CurrentQuestion is null)
            throw new GameException("Pas de question ouverte.");
        StartTimerFor(TimerSeconds);
    });

    // ---------- Duos et Synonymes ----------

    public Task FormTeams() => Mutate(g => g.FormTeams());

    public Task StartSynonyms() => Mutate(g => g.StartSynonyms());

    public Task SelectTurn(int teamNumber) => Mutate(g => g.SelectTurn(teamNumber));

    public Task BackToTeams() => Mutate(g => g.BackToTeams());

    public Task StartTurn() => Mutate(g =>
    {
        g.StartTurn();
        StartTimerFor(SynonymsSeconds);
    });

    public Task WordFound(int wordSeq) => Mutate(g => AfterWord(g, () => g.WordFound(wordSeq)));

    public Task WordPassed(int wordSeq) => Mutate(g => AfterWord(g, () => g.WordPassed(wordSeq)));

    /// <summary>Trouvé / Passer depuis le téléphone : seul le joueur qui fait deviner peut le faire.</summary>
    public Task PlayerWord(string connectionId, int wordSeq, bool found) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId) || g.Turn?.GiverId != playerId)
            throw new GameException("Ce n'est pas toi qui fais deviner.");
        AfterWord(g, () =>
        {
            if (found) g.WordFound(wordSeq);
            else g.WordPassed(wordSeq);
        });
    });

    // ---------- Drapeaux ----------

    public Task StartFlags() => Mutate(g =>
    {
        CancelTimer();
        g.StartFlags();
    });

    public Task StartFlagsWarmup() => Mutate(g =>
    {
        g.StartFlagsWarmup();
        StartTimerFor(FlagsCountdownSeconds + g.FlagsSettings.ShownCount * g.FlagsSettings.FlagSeconds);
    });

    public Task StartFlagsRound() => Mutate(g =>
    {
        g.StartFlagsRound();
        // Décompte + défilé ; la grille s'ouvre automatiquement à la fin (voir ExpireTimerAfter).
        StartTimerFor(FlagsCountdownSeconds + g.FlagsSettings.ShownCount * g.FlagsSettings.FlagSeconds);
    });

    public Task UpdateFlagsSettings(FlagsSettings settings) => Mutate(g => g.UpdateFlagsSettings(settings));

    public Task ResetFlagsSettings() => Mutate(g => g.UpdateFlagsSettings(DefaultFlagsSettings));

    // ---------- Géo ----------

    /// <summary>Lit content/villes.json au lancement de l'épreuve.</summary>
    public Task StartGeo() => Mutate(g =>
    {
        List<GeoCity> cities;
        try
        {
            cities = GeoContent.Load(GeoPath);
        }
        catch (QcmContentException ex)
        {
            throw new GameException(ex.Message);
        }
        CancelTimer();
        g.StartGeo(cities);
    });

    public Task StartGeoWarmup() => Mutate(g =>
    {
        g.StartGeoWarmup();
        StartTimerFor(g.GeoSettings.RoundSeconds);
    });

    public Task StartGeoRound() => Mutate(g =>
    {
        g.StartGeoRound();
        StartTimerFor(g.GeoSettings.RoundSeconds);
    });

    public Task PlaceGeoGuess(string connectionId, double lat, double lon) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId))
            throw new GameException("Tu n'as pas rejoint la partie.");
        g.PlaceGeoGuess(playerId, lat, lon);
    });

    public Task ShowGeoResults() => Mutate(g => g.ShowGeoResults());
    public Task EliminateGeoLoser(string? playerId) => Mutate(g => g.EliminateGeoLoser(playerId));
    public Task UpdateGeoSettings(GeoSettings settings) => Mutate(g => g.UpdateGeoSettings(settings));

    // ---------- Chronologie ----------

    public Task StartChrono() => Mutate(g =>
    {
        List<ChronoEvent> events;
        try
        {
            events = ChronoContent.Load(ChronoPath, ChronoImageFolder);
        }
        catch (QcmContentException ex)
        {
            throw new GameException(ex.Message);
        }
        CancelTimer();
        g.StartChrono(events);
    });

    public Task StartChronoWarmup() => Mutate(g =>
    {
        g.StartChronoWarmup();
        StartTimerFor(g.ChronoSettings.RoundSeconds);
    });

    public Task StartChronoRound() => Mutate(g =>
    {
        g.StartChronoRound();
        StartTimerFor(g.ChronoSettings.RoundSeconds);
    });

    public Task SubmitChronoOrder(string connectionId, int[] order) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId))
            throw new GameException("Tu n'as pas rejoint la partie.");
        g.SubmitChronoOrder(playerId, order);
    });

    /// <summary>Chemin de l'image du n-ième événement de la manche en cours (null si aucune).</summary>
    public string? ChronoImagePath(int index)
    {
        lock (_lock)
        {
            if (_game is not { Phase: Phase.ChronoPlaying or Phase.ChronoReveal, ChronoRound: { } round }) return null;
            if (index < 0 || index >= round.Events.Count || round.Events[index].Image is not { Length: > 0 } file) return null;
            var path = Path.GetFullPath(Path.Combine(ChronoImageFolder, file));
            return path.StartsWith(ChronoImageFolder, StringComparison.Ordinal) && File.Exists(path) ? path : null;
        }
    }

    public Task ShowChronoResults() => Mutate(g => g.ShowChronoResults());
    public Task EliminateChronoLoser(string? playerId) => Mutate(g => g.EliminateChronoLoser(playerId));
    public Task UpdateChronoSettings(ChronoSettings settings) => Mutate(g => g.UpdateChronoSettings(settings));

    // ---------- Voix ----------

    /// <summary>Lit content/voix.json au lancement de l'épreuve : on peut ajouter des extraits sans redémarrer.</summary>
    public Task StartVoices() => Mutate(g =>
    {
        List<VoiceExtract> extracts;
        try
        {
            extracts = VoicesContent.Load(VoicesJsonPath, VoicesAudioFolder);
        }
        catch (QcmContentException ex)
        {
            throw new GameException(ex.Message);
        }
        CancelTimer();
        g.StartVoices(extracts);
    });

    public Task StartVoicesWarmup() => Mutate(g =>
    {
        CancelTimer();
        g.StartVoicesWarmup();
        if (!g.VoicesSettings.TimerAfterExtract) StartVoicesTimer(g);
    });

    public Task StartVoicesRound() => Mutate(g =>
    {
        CancelTimer();
        g.StartVoicesRound();
        if (!g.VoicesSettings.TimerAfterExtract) StartVoicesTimer(g);
    });

    /// <summary>L'écran animateur signale la fin de l'extrait : le chrono de réponse démarre (une seule fois).</summary>
    public Task VoicesExtractEnded() => Mutate(g =>
    {
        if (g.Phase == Phase.VoicesPlaying && g.VoicesRound is { TimerStarted: false }) StartVoicesTimer(g);
    });

    /// <summary>Démarrage manuel du chrono (extrait qui ne se lance pas, ou pour aller plus vite).</summary>
    public Task StartVoicesTimerNow() => Mutate(g =>
    {
        if (g.Phase != Phase.VoicesPlaying || g.VoicesRound is null) throw new GameException("Aucun extrait en cours.");
        if (!g.VoicesRound.TimerStarted) StartVoicesTimer(g);
    });

    private void StartVoicesTimer(GameState g)
    {
        g.VoicesRound!.TimerStarted = true;
        StartTimerFor(g.VoicesSettings.AnswerSeconds);
    }

    public Task SubmitVoiceAnswer(string connectionId, string text) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId))
            throw new GameException("Tu n'as pas rejoint la partie.");
        g.SubmitVoiceAnswer(playerId, text);
    });

    public Task ToggleVoiceAnswer(string playerId) => Mutate(g => g.ToggleVoiceAnswer(playerId));
    public Task ShowVoicesResults() => Mutate(g => g.ShowVoicesResults());
    public Task EliminateVoicesLoser(string? playerId) => Mutate(g => g.EliminateVoicesLoser(playerId));
    public Task UpdateVoicesSettings(VoicesSettings settings) => Mutate(g => g.UpdateVoicesSettings(settings));

    /// <summary>Chemin du fichier audio de l'extrait en cours (null si aucun extrait n'est à écouter).</summary>
    public string? CurrentAudioPath()
    {
        lock (_lock)
        {
            if (_game is not { Phase: Phase.VoicesPlaying or Phase.VoicesReview, VoicesRound: { } round }) return null;
            var path = Path.GetFullPath(Path.Combine(VoicesAudioFolder, round.Extract.File));
            // Pas de sortie du dossier des extraits (« ../ » dans voix.json).
            return path.StartsWith(VoicesAudioFolder, StringComparison.Ordinal) && File.Exists(path) ? path : null;
        }
    }

    public Task ShowFlagsResults() => Mutate(g => g.ShowFlagsResults());

    public Task EliminateFlagsLoser() => Mutate(g => g.EliminateFlagsLoser());

    public Task ToggleFlag(string connectionId, string code) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId))
            throw new GameException("Tu n'as pas rejoint la partie.");
        g.ToggleFlag(playerId, code);
    });

    private void AfterWord(GameState g, Action action)
    {
        action();
        // Plus de mots : le tour s'est terminé tout seul, on coupe le chrono.
        if (g.Phase != Phase.SynonymsRunning) CancelTimer();
    }

    private void StartTimerFor(double seconds)
    {
        var duration = TimeSpan.FromSeconds(seconds);
        var token = ++_timerToken;
        _timerDurationMs = (int)duration.TotalMilliseconds;
        _timerEndsAt = clock.GetUtcNow() + duration;
        _ = ExpireTimerAfter(duration, token);
    }

    public Task Reveal() => Mutate(g =>
    {
        CancelTimer();
        g.Reveal();
    });

    public Task SetScoresVisible(bool visible) => Mutate(g => g.SetScoresVisible(visible));

    public Task RemovePlayer(string playerId) => Mutate(g =>
    {
        g.RemovePlayer(playerId);
        foreach (var conn in _playerByConnection.Where(kv => kv.Value == playerId).Select(kv => kv.Key).ToList())
            _playerByConnection.Remove(conn);
    });

    // ---------- Joueurs ----------

    public async Task<JoinResult> Join(string connectionId, string code, string pseudo)
    {
        JoinResult result;
        lock (_lock)
        {
            if (_game is null) return new JoinResult(false, null, "Aucune partie en cours.");
            try
            {
                var player = _game.Join(code, pseudo, Guid.NewGuid().ToString("N"));
                _playerByConnection[connectionId] = player.Id;
                result = new JoinResult(true, player.Id, null);
            }
            catch (GameException ex)
            {
                return new JoinResult(false, null, ex.Message);
            }
        }
        await Broadcast();
        return result;
    }

    /// <summary>Reconnexion d'un téléphone avec l'identifiant gardé en local.</summary>
    public async Task<bool> Rejoin(string connectionId, string playerId)
    {
        lock (_lock)
        {
            var player = _game?.FindPlayer(playerId);
            if (player is null) return false;
            _playerByConnection[connectionId] = player.Id;
            player.Connected = true;
        }
        await Broadcast();
        return true;
    }

    public Task Answer(string connectionId, int choice) => Mutate(g =>
    {
        if (!_playerByConnection.TryGetValue(connectionId, out var playerId))
            throw new GameException("Tu n'as pas rejoint la partie.");
        g.Answer(playerId, choice);
    });

    public async Task Disconnected(string connectionId)
    {
        lock (_lock)
        {
            if (!_playerByConnection.Remove(connectionId, out var playerId)) return;
            if (!_playerByConnection.ContainsValue(playerId) && _game?.FindPlayer(playerId) is { } p)
                p.Connected = false;
        }
        await Broadcast();
    }

    // ---------- États envoyés aux écrans ----------

    public HostStateDto GetHostState()
    {
        lock (_lock) return BuildHostState();
    }

    public PlayerStateDto GetPlayerState(string connectionId)
    {
        lock (_lock)
        {
            _playerByConnection.TryGetValue(connectionId, out var playerId);
            return BuildPlayerState(playerId);
        }
    }

    private async Task Mutate(Action<GameState> action)
    {
        lock (_lock)
        {
            if (_game is null) throw new GameException("Aucune partie en cours.");
            action(_game);
        }
        await Broadcast();
    }

    private async Task Broadcast()
    {
        HostStateDto hostState;
        List<(string Connection, PlayerStateDto State)> players;
        lock (_lock)
        {
            hostState = BuildHostState();
            players = _playerByConnection.Select(kv => (kv.Key, BuildPlayerState(kv.Value))).ToList();
        }

        var sends = new List<Task> { hub.Clients.Group(HostGroup).SendAsync("hostState", hostState) };
        sends.AddRange(players.Select(p => hub.Clients.Client(p.Connection).SendAsync("playerState", p.State)));
        await Task.WhenAll(sends);
    }

    private HostStateDto BuildHostState()
    {
        var g = _game;
        if (g is null)
        {
            return new HostStateDto(false, null, null, null, _contentError, nameof(Phase.Lobby), [], null, null, null, 0,
                null, false, false, null, [], null, null, 0, false, null, null, null, null);
        }

        var revealed = g.Phase == Phase.Reveal;
        return new HostStateDto(
            HasGame: true,
            Code: g.Code,
            JoinUrl: $"{lan.BaseUrl}/play?code={g.Code}",
            ContentTitle: _contentTitle,
            ContentError: null,
            Phase: g.Phase.ToString(),
            Players: g.Players.Select(p => new HostPlayerDto(p.Id, p.Pseudo, p.Connected, g.Answers.ContainsKey(p.Id), p.Eliminated)).ToList(),
            Question: QuestionOf(g),
            CorrectAnswer: revealed ? g.CurrentQuestion?.Answer : null,
            Distribution: revealed ? g.AnswerDistribution() : null,
            AnswersCount: g.Answers.Count,
            Timer: TimerOf(),
            HasNextQuestion: g.HasNextQuestion,
            ScoresVisible: g.ScoresVisible,
            // Le classement n'est envoyé que s'il est révélé : rien à espionner côté navigateur.
            Ranking: g.ScoresVisible ? RankingOf(g) : null,
            Teams: g.Teams.Select(t => TeamOf(g, t)).ToList(),
            Turn: TurnOf(g),
            // Le mot part vers l'écran animateur pour qu'il puisse vérifier en cas de doute (il reste masqué à l'écran).
            Word: g.Phase == Phase.SynonymsRunning ? g.Turn?.Word : null,
            WordsLeft: g.WordsLeft,
            AllTurnsDone: g.AllTurnsDone,
            Flags: FlagsHostOf(g),
            Voices: VoicesHostOf(g),
            Geo: GeoHostOf(g),
            Chrono: ChronoHostOf(g));
    }

    private static TeamDto TeamOf(GameState g, Team t) => new(
        t.Number,
        t.MemberIds.Select(id => new TeamMemberDto(id, g.FindPlayer(id)?.Pseudo ?? "?")).ToList(),
        t.Found,
        t.TurnsDone,
        t.MemberIds.Count);

    private TurnDto? TurnOf(GameState g) => g.Turn is not { } turn
        ? null
        : new TurnDto(
            turn.Team.Number,
            turn.GiverId,
            g.FindPlayer(turn.GiverId)?.Pseudo ?? "?",
            turn.GuesserIds.Select(id => g.FindPlayer(id)?.Pseudo ?? "?").ToList(),
            turn.Found,
            turn.Passed,
            turn.WordSeq,
            SynonymsSeconds);

    private PlayerStateDto BuildPlayerState(string? playerId)
    {
        var g = _game;
        var player = g?.FindPlayer(playerId);
        if (g is null || player is null)
            return new PlayerStateDto(false, g?.Code, null, null, nameof(Phase.Lobby), null, null, null, null, false, null,
                null, null, null, null, false, null, null, null, null);

        int? myAnswer = g.Answers.TryGetValue(player.Id, out var a) ? a : null;
        return new PlayerStateDto(
            Joined: true,
            Code: g.Code,
            PlayerId: player.Id,
            Pseudo: player.Pseudo,
            Phase: g.Phase.ToString(),
            Question: QuestionOf(g),
            MyAnswer: myAnswer,
            CorrectAnswer: g.Phase == Phase.Reveal ? g.CurrentQuestion?.Answer : null,
            Timer: TimerOf(),
            ScoresVisible: g.ScoresVisible,
            Ranking: g.ScoresVisible ? RankingOf(g) : null,
            MyTeam: g.TeamOf(player.Id) is { } team ? TeamOf(g, team) : null,
            Turn: TurnOf(g),
            Role: RoleOf(g, player.Id),
            Word: g.Phase == Phase.SynonymsRunning && g.Turn?.GiverId == player.Id ? g.Turn.Word : null,
            Eliminated: player.Eliminated,
            Flags: FlagsPlayerOf(g, player),
            Voices: VoicesPlayerOf(g, player),
            Geo: GeoPlayerOf(g, player),
            Chrono: ChronoPlayerOf(g, player));
    }

    private static bool IsChronoPhase(GameState g) =>
        g.Phase is Phase.ChronoIntro or Phase.ChronoPlaying or Phase.ChronoReveal or Phase.ChronoResults;

    /// <summary>Les années ne partent vers les écrans qu'à la correction.</summary>
    private static List<ChronoEventDto> ChronoEventsOf(GameState g, bool correctOrder)
    {
        var round = g.ChronoRound;
        if (round is null || g.Phase is not (Phase.ChronoPlaying or Phase.ChronoReveal)) return [];
        var reveal = g.Phase == Phase.ChronoReveal;
        var indices = correctOrder && reveal ? round.CorrectOrder : Enumerable.Range(0, round.Events.Count);
        return indices.Select(i =>
        {
            var e = round.Events[i];
            var imageUrl = string.IsNullOrWhiteSpace(e.Image) ? null : $"/api/chrono/image?i={i}&r={round.GetHashCode():x}";
            return new ChronoEventDto(i, e.Label, reveal ? e.Year : null, e.Emoji, imageUrl);
        }).ToList();
    }

    private static ChronoHostDto? ChronoHostOf(GameState g)
    {
        if (!IsChronoPhase(g)) return null;
        var round = g.ChronoRound;
        var reveal = g.Phase == Phase.ChronoReveal;
        return new ChronoHostDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.ChronoSettings.Rounds,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            Events: ChronoEventsOf(g, correctOrder: true),
            Players: g.Chrono.Participants
                .Select(id => g.FindPlayer(id))
                .OfType<Player>()
                .Select(p => new ChronoPlayerResultDto(p.Id, p.Pseudo, round?.Orders.ContainsKey(p.Id) ?? false,
                    reveal ? round!.Results.GetValueOrDefault(p.Id) : null))
                .ToList(),
            HasNextRound: g.HasNextChronoRound,
            Losers: g.Phase == Phase.ChronoResults
                ? g.Chrono.Losers.Select(id => g.FindPlayer(id)).OfType<Player>().Select(p => new TeamMemberDto(p.Id, p.Pseudo)).ToList()
                : [],
            EliminatedPseudo: g.FindPlayer(g.Chrono.EliminatedId)?.Pseudo,
            Settings: g.ChronoSettings,
            CanEditSettings: g.Phase != Phase.ChronoPlaying);
    }

    private static ChronoPlayerStateDto? ChronoPlayerOf(GameState g, Player player)
    {
        if (!IsChronoPhase(g)) return null;
        var round = g.ChronoRound;
        var reveal = g.Phase == Phase.ChronoReveal;
        return new ChronoPlayerStateDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.ChronoSettings.Rounds,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            Participant: g.Chrono.Participants.Contains(player.Id),
            Events: ChronoEventsOf(g, correctOrder: false),
            MyOrder: round?.Orders.GetValueOrDefault(player.Id),
            CorrectOrder: reveal ? round?.CorrectOrder : null,
            MyGood: reveal && round!.Results.TryGetValue(player.Id, out var good) ? good : null,
            Losers: g.Phase == Phase.ChronoResults ? PseudosOf(g, g.Chrono.Losers) : [],
            EliminatedPseudo: g.FindPlayer(g.Chrono.EliminatedId)?.Pseudo);
    }

    private static bool IsGeoPhase(GameState g) =>
        g.Phase is Phase.GeoIntro or Phase.GeoPlaying or Phase.GeoReveal or Phase.GeoResults;

    private static GeoPointDto? PointOf(GeoGuess? g) => g is null ? null : new GeoPointDto(g.Lat, g.Lon);

    private static GeoHostDto? GeoHostOf(GameState g)
    {
        if (!IsGeoPhase(g)) return null;
        var round = g.GeoRound;
        var reveal = g.Phase == Phase.GeoReveal;
        var inRound = g.Phase is Phase.GeoPlaying or Phase.GeoReveal;
        return new GeoHostDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.GeoSettings.Rounds,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            CityName: inRound ? round?.City.Name : null,
            Target: reveal && round is not null ? new GeoPointDto(round.City.Lat, round.City.Lon) : null,
            Players: g.Geo.Participants
                .Select(id => g.FindPlayer(id))
                .OfType<Player>()
                .Select(p =>
                {
                    var guess = round?.Guesses.GetValueOrDefault(p.Id);
                    var result = reveal ? round!.Results.GetValueOrDefault(p.Id) : null;
                    // Pendant la manche, la TV montre seulement qui a posé son repère, pas où.
                    return new GeoPlayerDto(p.Id, p.Pseudo, guess is not null, reveal ? PointOf(guess) : null,
                        result?.DistanceKm, result?.Points);
                })
                .ToList(),
            HasNextRound: g.HasNextGeoRound,
            Losers: g.Phase == Phase.GeoResults
                ? g.Geo.Losers.Select(id => g.FindPlayer(id)).OfType<Player>().Select(p => new TeamMemberDto(p.Id, p.Pseudo)).ToList()
                : [],
            EliminatedPseudo: g.FindPlayer(g.Geo.EliminatedId)?.Pseudo,
            Settings: g.GeoSettings,
            CanEditSettings: g.Phase != Phase.GeoPlaying);
    }

    private static GeoPlayerStateDto? GeoPlayerOf(GameState g, Player player)
    {
        if (!IsGeoPhase(g)) return null;
        var round = g.GeoRound;
        var reveal = g.Phase == Phase.GeoReveal;
        var result = reveal ? round?.Results.GetValueOrDefault(player.Id) : null;
        return new GeoPlayerStateDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.GeoSettings.Rounds,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            Participant: g.Geo.Participants.Contains(player.Id),
            CityName: g.Phase is Phase.GeoPlaying or Phase.GeoReveal ? round?.City.Name : null,
            MyGuess: PointOf(round?.Guesses.GetValueOrDefault(player.Id)),
            Target: reveal && round is not null ? new GeoPointDto(round.City.Lat, round.City.Lon) : null,
            MyDistanceKm: result?.DistanceKm,
            MyPoints: result?.Points,
            Losers: g.Phase == Phase.GeoResults ? PseudosOf(g, g.Geo.Losers) : [],
            EliminatedPseudo: g.FindPlayer(g.Geo.EliminatedId)?.Pseudo);
    }

    private static bool IsVoicesPhase(GameState g) =>
        g.Phase is Phase.VoicesIntro or Phase.VoicesPlaying or Phase.VoicesReview or Phase.VoicesResults;

    private static VoicesHostDto? VoicesHostOf(GameState g)
    {
        if (!IsVoicesPhase(g)) return null;
        var round = g.VoicesRound;
        var review = g.Phase == Phase.VoicesReview;
        var listening = g.Phase is Phase.VoicesPlaying or Phase.VoicesReview;
        return new VoicesHostDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.VoicesRoundsTotal,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            // Le numéro dans l'adresse évite que le navigateur rejoue l'extrait précédent depuis son cache.
            AudioUrl: listening && round is not null ? $"/api/voix/audio?r={round.GetHashCode():x}" : null,
            TimerStarted: round?.TimerStarted ?? false,
            Answers: g.VoicesParticipants
                .Select(id => g.FindPlayer(id))
                .OfType<Player>()
                .Select(p =>
                {
                    string? text = null;
                    var answered = round?.Answers.TryGetValue(p.Id, out text) ?? false;
                    // Pendant l'écoute, la TV montre seulement qui a répondu, pas ce qu'il a répondu.
                    return new VoiceAnswerDto(p.Id, p.Pseudo, answered, review ? text : null,
                        review && round!.Validated.TryGetValue(p.Id, out var ok) ? ok : null);
                })
                .ToList(),
            CorrectAnswer: review ? round?.Extract.Answer : null,
            HasNextRound: g.HasNextVoicesRound,
            HasWarmup: g.HasVoicesWarmup,
            HasTiebreakExtract: g.HasVoicesTiebreakExtract,
            Losers: g.Phase == Phase.VoicesResults
                ? g.VoicesLosers.Select(id => g.FindPlayer(id)).OfType<Player>().Select(p => new TeamMemberDto(p.Id, p.Pseudo)).ToList()
                : [],
            EliminatedPseudo: g.FindPlayer(g.VoicesEliminatedId)?.Pseudo,
            Settings: g.VoicesSettings,
            CanEditSettings: g.Phase != Phase.VoicesPlaying);
    }

    private static VoicesPlayerStateDto? VoicesPlayerOf(GameState g, Player player)
    {
        if (!IsVoicesPhase(g)) return null;
        var round = g.VoicesRound;
        var review = g.Phase == Phase.VoicesReview;
        string? mine = null;
        round?.Answers.TryGetValue(player.Id, out mine);
        return new VoicesPlayerStateDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.VoicesRoundsTotal,
            IsWarmup: round?.IsWarmup ?? false,
            IsTieBreak: round?.IsTieBreak ?? false,
            Participant: g.VoicesParticipants.Contains(player.Id),
            MyAnswer: mine,
            TimerStarted: round?.TimerStarted ?? false,
            CorrectAnswer: review ? round?.Extract.Answer : null,
            MyValidated: review && round!.Validated.TryGetValue(player.Id, out var ok) ? ok : null,
            Losers: g.Phase == Phase.VoicesResults ? PseudosOf(g, g.VoicesLosers) : [],
            EliminatedPseudo: g.FindPlayer(g.VoicesEliminatedId)?.Pseudo);
    }

    private static bool IsFlagsPhase(GameState g) =>
        g.Phase is Phase.FlagsIntro or Phase.FlagsShowing or Phase.FlagsPicking or Phase.FlagsRoundEnd or Phase.FlagsResults;

    /// <summary>Pendant l'épreuve des drapeaux, le classement affiché est celui de l'épreuve (reparti de zéro).</summary>
    private static IReadOnlyList<RankingEntry> RankingOf(GameState g) =>
        IsFlagsPhase(g) ? g.FlagsRanking()
        : IsVoicesPhase(g) ? g.VoicesRanking()
        : IsGeoPhase(g) ? g.GeoRanking()
        : IsChronoPhase(g) ? g.ChronoRanking()
        : g.Ranking();

    private FlagsHostDto? FlagsHostOf(GameState g)
    {
        if (!IsFlagsPhase(g)) return null;
        var round = g.FlagsRound;
        var showGrid = g.Phase is Phase.FlagsPicking or Phase.FlagsRoundEnd;
        return new FlagsHostDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.FlagsSettings.Rounds,
            IsTieBreak: g.FlagsInTieBreak,
            IsWarmup: round?.IsWarmup ?? false,
            IsHard: round?.IsHard ?? false,
            CountdownMs: FlagsCountdownSeconds * 1000,
            FlagMs: (int)(g.FlagsSettings.FlagSeconds * 1000),
            Shown: g.Phase == Phase.FlagsShowing ? round?.Shown : null,
            Grid: showGrid ? round?.Grid : null,
            Correct: g.Phase == Phase.FlagsRoundEnd ? round?.Correct.ToList() : null,
            Participants: g.FlagsParticipants
                .Select(id => g.FindPlayer(id))
                .Where(p => p is not null)
                .Select(p => new FlagsPlayerDto(p!.Id, p.Pseudo, round?.Picks.GetValueOrDefault(p.Id)?.Count ?? 0))
                .ToList(),
            HasNextRound: g.HasNextFlagsRound,
            Losers: PseudosOf(g, g.Phase == Phase.FlagsResults ? g.FlagsLosers : []),
            EliminatedPseudo: g.FindPlayer(g.FlagsEliminatedId)?.Pseudo,
            Settings: g.FlagsSettings,
            CanEditSettings: g.Phase is not (Phase.FlagsShowing or Phase.FlagsPicking));
    }

    private static FlagsPlayerStateDto? FlagsPlayerOf(GameState g, Player player)
    {
        if (!IsFlagsPhase(g)) return null;
        var round = g.FlagsRound;
        var showGrid = g.Phase is Phase.FlagsPicking or Phase.FlagsRoundEnd;
        var ended = g.Phase == Phase.FlagsRoundEnd;
        return new FlagsPlayerStateDto(
            Round: round?.Number ?? 0,
            RoundsTotal: g.FlagsSettings.Rounds,
            IsTieBreak: g.FlagsInTieBreak,
            IsWarmup: round?.IsWarmup ?? false,
            Participant: g.FlagsParticipants.Contains(player.Id),
            MaxPicks: g.FlagsSettings.MaxPicks,
            Grid: showGrid ? round?.Grid : null,
            MyPicks: round?.Picks.GetValueOrDefault(player.Id)?.ToList() ?? [],
            Correct: ended ? round?.Correct.ToList() : null,
            MyRoundScore: ended && round!.Results.TryGetValue(player.Id, out var score) ? score : null,
            Losers: PseudosOf(g, g.Phase == Phase.FlagsResults ? g.FlagsLosers : []),
            EliminatedPseudo: g.FindPlayer(g.FlagsEliminatedId)?.Pseudo);
    }

    private static IReadOnlyList<string> PseudosOf(GameState g, IEnumerable<string> ids) =>
        ids.Select(id => g.FindPlayer(id)?.Pseudo).OfType<string>().ToList();

    private static string? RoleOf(GameState g, string playerId)
    {
        if (g.Turn is null || g.Phase is not (Phase.SynonymsReady or Phase.SynonymsRunning or Phase.SynonymsTurnEnd))
            return null;
        if (g.Turn.GiverId == playerId) return "giver";
        return g.Turn.Team.MemberIds.Contains(playerId) ? "guesser" : "spectator";
    }

    private QuestionDto? QuestionOf(GameState g) =>
        g.CurrentQuestion is { } q && g.Phase is Phase.Question or Phase.Locked or Phase.Reveal
            ? new QuestionDto(g.QuestionIndex, g.Questions.Count, q.Text, q.Choices, TimerSeconds)
            : null;

    private TimerDto? TimerOf()
    {
        if (_timerEndsAt is not { } ends) return null;
        var remaining = (int)Math.Max(0, (ends - clock.GetUtcNow()).TotalMilliseconds);
        return new TimerDto(_timerDurationMs, remaining);
    }

    private void CancelTimer()
    {
        _timerToken++;
        _timerEndsAt = null;
    }

    private async Task ExpireTimerAfter(TimeSpan duration, int token)
    {
        await Task.Delay(duration, clock);
        lock (_lock)
        {
            if (token != _timerToken || _game is null) return;
            _timerEndsAt = null;
            var before = _game.Phase;
            _game.OnTimerExpired();
            // Fin du défilé : le chrono de la grille démarre tout de suite.
            if (before == Phase.FlagsShowing && _game.Phase == Phase.FlagsPicking)
                StartTimerFor(_game.FlagsSettings.PickSeconds);
        }
        await Broadcast();
    }

    private static string NewCode() =>
        string.Concat(Enumerable.Range(0, 4).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]));
}
