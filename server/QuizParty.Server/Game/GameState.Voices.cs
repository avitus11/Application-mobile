namespace QuizParty.Server.Game;

/// <summary>Règles de l'épreuve Voix, modifiables par l'animateur entre deux extraits.</summary>
public sealed record VoicesSettings(int AnswerSeconds = 20, bool TimerAfterExtract = true)
{
    public const int MinAnswerSeconds = 5, MaxAnswerSeconds = 120;

    public VoicesSettings Normalized() =>
        this with { AnswerSeconds = Math.Clamp(AnswerSeconds, MinAnswerSeconds, MaxAnswerSeconds) };
}

/// <summary>Une manche : un extrait, les réponses tapées, puis la correction.</summary>
public sealed class VoicesRound(int number, VoiceExtract extract, bool isWarmup, bool isTieBreak)
{
    public int Number { get; } = number;
    public VoiceExtract Extract { get; } = extract;
    public bool IsWarmup { get; } = isWarmup;
    public bool IsTieBreak { get; } = isTieBreak;
    public Dictionary<string, string> Answers { get; } = [];
    /// <summary>Validation de chaque réponse : proposée automatiquement, corrigeable par l'animateur.</summary>
    public Dictionary<string, bool> Validated { get; } = [];
    /// <summary>Points ajoutés au classement (une seule fois, quand on passe à la suite).</summary>
    public bool Finalized { get; set; }
    /// <summary>Le chrono de réponse a démarré (au début ou à la fin de l'extrait selon les règles).</summary>
    public bool TimerStarted { get; set; }
}

public sealed partial class GameState
{
    public const int MaxVoiceAnswerLength = 40;

    private readonly HashSet<string> _voicesParticipants = [];
    private readonly Dictionary<string, int> _voiceScores = [];
    private readonly Dictionary<string, int> _voiceTieScores = [];
    private List<VoiceExtract> _voiceMain = [];
    private Queue<VoiceExtract> _voiceWarmups = new();
    private Queue<VoiceExtract> _voiceTiebreaks = new();
    private int _voicesRoundCount;

    public VoicesSettings VoicesSettings { get; private set; } = new();
    public VoicesRound? VoicesRound { get; private set; }
    public IReadOnlySet<string> VoicesParticipants => _voicesParticipants;
    public IReadOnlyDictionary<string, int> VoiceScores => _voiceScores;
    public bool VoicesInTieBreak { get; private set; }
    public IReadOnlyList<string> VoicesLosers { get; private set; } = [];
    public string? VoicesEliminatedId { get; private set; }
    public int VoicesRoundsTotal => _voiceMain.Count;
    public bool HasNextVoicesRound => !VoicesInTieBreak && _voicesRoundCount < _voiceMain.Count;
    public bool HasVoicesWarmup => _voiceWarmups.Count > 0;
    public bool HasVoicesTiebreakExtract => _voiceTiebreaks.Count > 0;

    /// <summary>Lance l'épreuve Voix avec les extraits de content/voix.json : classement remis à zéro.</summary>
    public void StartVoices(IReadOnlyList<VoiceExtract> extracts)
    {
        if (Phase is not (Phase.Finished or Phase.Duos or Phase.SynonymsIdle or Phase.FlagsResults or Phase.VoicesResults))
            throw new GameException("Impossible de lancer l'épreuve Voix maintenant.");
        if (Phase == Phase.FlagsResults && FlagsEliminatedId is null)
            throw new GameException("Termine d'abord l'élimination en cours.");
        if (Phase == Phase.VoicesResults && VoicesEliminatedId is null)
            throw new GameException("Termine d'abord l'élimination en cours.");

        var alive = _players.Where(p => !p.Eliminated).Select(p => p.Id).ToList();
        if (alive.Count < 2) throw new GameException("Il faut au moins 2 joueurs encore en jeu.");

        _voiceMain = extracts.Where(e => !e.Warmup && !e.Tiebreak).ToList();
        _voiceWarmups = new Queue<VoiceExtract>(extracts.Where(e => e.Warmup));
        _voiceTiebreaks = new Queue<VoiceExtract>(extracts.Where(e => e.Tiebreak && !e.Warmup));
        _voicesParticipants.Clear();
        _voicesParticipants.UnionWith(alive);
        _voiceScores.Clear();
        _voiceTieScores.Clear();
        foreach (var id in alive) _voiceScores[id] = 0;
        _voicesRoundCount = 0;
        VoicesInTieBreak = false;
        VoicesLosers = [];
        VoicesEliminatedId = null;
        VoicesRound = null;
        Turn = null;
        Phase = Phase.VoicesIntro;
    }

    public void UpdateVoicesSettings(VoicesSettings settings)
    {
        if (Phase is Phase.VoicesPlaying) throw new GameException("Attends la fin de l'extrait pour changer les règles.");
        VoicesSettings = settings.Normalized();
    }

    /// <summary>Tour de chauffe : un extrait marqué "warmup", points non comptés.</summary>
    public void StartVoicesWarmup()
    {
        var beforeFirst = Phase == Phase.VoicesIntro || (Phase == Phase.VoicesReview && VoicesRound?.IsWarmup == true);
        if (!beforeFirst) throw new GameException("Le tour de chauffe se joue avant le premier extrait.");
        if (_voiceWarmups.Count == 0) throw new GameException("Aucun extrait marqué \"warmup\" dans voix.json.");
        FinalizeVoicesRound();
        VoicesRound = new VoicesRound(0, _voiceWarmups.Dequeue(), isWarmup: true, isTieBreak: false);
        Phase = Phase.VoicesPlaying;
    }

    /// <summary>Extrait suivant (ou départage entre ex æquo s'il reste un extrait "tiebreak").</summary>
    public void StartVoicesRound()
    {
        var tieBreak = Phase == Phase.VoicesResults && VoicesLosers.Count > 1 && VoicesEliminatedId is null;
        if (!tieBreak && !(Phase is Phase.VoicesIntro || (Phase == Phase.VoicesReview && (HasNextVoicesRound || VoicesRound?.IsWarmup == true))))
            throw new GameException("Impossible de lancer un extrait maintenant.");

        FinalizeVoicesRound();
        if (tieBreak)
        {
            if (_voiceTiebreaks.Count == 0)
                throw new GameException("Plus d'extrait de départage : choisis toi-même qui est éliminé.");
            VoicesInTieBreak = true;
            _voicesParticipants.Clear();
            _voicesParticipants.UnionWith(VoicesLosers);
            _voiceTieScores.Clear();
            foreach (var id in VoicesLosers) _voiceTieScores[id] = 0;
            VoicesRound = new VoicesRound(0, _voiceTiebreaks.Dequeue(), isWarmup: false, isTieBreak: true);
        }
        else
        {
            _voicesRoundCount++;
            VoicesRound = new VoicesRound(_voicesRoundCount, _voiceMain[_voicesRoundCount - 1], isWarmup: false, isTieBreak: false);
        }
        Phase = Phase.VoicesPlaying;
    }

    /// <summary>Le joueur envoie (ou corrige) sa réponse tant que le chrono tourne.</summary>
    public void SubmitVoiceAnswer(string playerId, string? text)
    {
        if (Phase != Phase.VoicesPlaying || VoicesRound is null) throw new GameException("Les réponses sont fermées.");
        if (!_voicesParticipants.Contains(playerId)) throw new GameException("Tu ne participes pas à cet extrait.");
        var clean = (text ?? "").Trim();
        if (clean.Length > MaxVoiceAnswerLength) clean = clean[..MaxVoiceAnswerLength];
        if (clean.Length == 0) VoicesRound.Answers.Remove(playerId);
        else VoicesRound.Answers[playerId] = clean;
    }

    /// <summary>Fin du chrono : réponses bloquées, validation automatique proposée à l'animateur.</summary>
    public void EndVoicesAnswering()
    {
        if (Phase != Phase.VoicesPlaying || VoicesRound is null) return;
        var extract = VoicesRound.Extract;
        foreach (var id in _voicesParticipants)
        {
            VoicesRound.Answers.TryGetValue(id, out var answer);
            VoicesRound.Validated[id] = AnswerMatcher.IsMatch(answer, extract.Answer, extract.Accept);
        }
        Phase = Phase.VoicesReview;
    }

    /// <summary>L'animateur corrige la validation automatique (faute d'orthographe, surnom…).</summary>
    public void ToggleVoiceAnswer(string playerId)
    {
        if (Phase != Phase.VoicesReview || VoicesRound is null || VoicesRound.Finalized)
            throw new GameException("Pas de correction en cours.");
        if (!VoicesRound.Validated.TryGetValue(playerId, out var ok)) throw new GameException("Joueur inconnu.");
        VoicesRound.Validated[playerId] = !ok;
    }

    public void ShowVoicesResults()
    {
        if (Phase != Phase.VoicesReview || HasNextVoicesRound || VoicesRound?.IsWarmup == true)
            throw new GameException("Tous les extraits n'ont pas été joués.");
        FinalizeVoicesRound();

        var scores = VoicesInTieBreak ? _voiceTieScores : _voiceScores;
        var present = scores.Where(kv => FindPlayer(kv.Key) is not null).ToList();
        var min = present.Min(kv => kv.Value);
        VoicesLosers = present.Where(kv => kv.Value == min).Select(kv => kv.Key).ToList();
        Phase = Phase.VoicesResults;
    }

    /// <summary>
    /// Élimine le dernier. En cas d'égalité sans extrait de départage disponible,
    /// l'animateur désigne lui-même l'éliminé parmi les ex æquo.
    /// </summary>
    public void EliminateVoicesLoser(string? playerId = null)
    {
        if (Phase != Phase.VoicesResults) throw new GameException("Pas de résultat à valider.");
        if (VoicesEliminatedId is not null) throw new GameException("L'élimination est déjà faite.");
        var target = playerId ?? (VoicesLosers.Count == 1 ? VoicesLosers[0] : null);
        if (target is null || !VoicesLosers.Contains(target))
            throw new GameException("Égalité : joue un départage ou choisis qui éliminer parmi les derniers.");

        var loser = FindPlayer(target) ?? throw new GameException("Joueur introuvable.");
        loser.Eliminated = true;
        VoicesEliminatedId = loser.Id;
    }

    public IReadOnlyList<RankingEntry> VoicesRanking() => RankBy(_voiceScores);

    /// <summary>Ajoute les points de la manche corrigée (une seule fois ; jamais pour le tour de chauffe).</summary>
    private void FinalizeVoicesRound()
    {
        var round = VoicesRound;
        if (round is null || round.Finalized || Phase != Phase.VoicesReview) return;
        round.Finalized = true;
        if (round.IsWarmup) return;
        var scores = round.IsTieBreak ? _voiceTieScores : _voiceScores;
        foreach (var (id, ok) in round.Validated)
            if (ok) scores[id] = scores.GetValueOrDefault(id) + 1;
    }
}
