namespace QuizParty.Server.Game;

public sealed record TimerDto(int DurationMs, int RemainingMs);

public sealed record QuestionDto(int Index, int Count, string Text, string[] Choices, int Duration);

public sealed record TeamMemberDto(string Id, string Pseudo);

public sealed record TeamDto(int Number, IReadOnlyList<TeamMemberDto> Members, int Found, int TurnsDone, int TurnsTotal);

public sealed record TurnDto(int TeamNumber, string GiverId, string GiverPseudo, IReadOnlyList<string> Guessers, int Found, int Passed, int WordSeq, int Seconds);

public sealed record FlagsPlayerDto(string Id, string Pseudo, int Picks);

public sealed record FlagsHostDto(
    int Round,
    int RoundsTotal,
    bool IsTieBreak,
    bool IsWarmup,
    bool IsHard,
    int CountdownMs,
    int FlagMs,
    /// <summary>Les 10 drapeaux du défilé : seulement pendant le défilé, et seulement pour la TV.</summary>
    IReadOnlyList<string>? Shown,
    IReadOnlyList<string>? Grid,
    IReadOnlyList<string>? Correct,
    IReadOnlyList<FlagsPlayerDto> Participants,
    bool HasNextRound,
    IReadOnlyList<string> Losers,
    string? EliminatedPseudo,
    FlagsSettings Settings,
    bool CanEditSettings);

public sealed record FlagsPlayerStateDto(
    int Round,
    int RoundsTotal,
    bool IsTieBreak,
    bool IsWarmup,
    bool Participant,
    int MaxPicks,
    IReadOnlyList<string>? Grid,
    IReadOnlyList<string> MyPicks,
    IReadOnlyList<string>? Correct,
    int? MyRoundScore,
    IReadOnlyList<string> Losers,
    string? EliminatedPseudo);

public sealed record VoiceAnswerDto(string PlayerId, string Pseudo, bool Answered, string? Text, bool? Validated);

public sealed record VoicesHostDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    /// <summary>Adresse de l'extrait (lisible uniquement depuis le PC animateur).</summary>
    string? AudioUrl,
    bool TimerStarted,
    IReadOnlyList<VoiceAnswerDto> Answers,
    /// <summary>La personnalité : seulement après la fin du chrono.</summary>
    string? CorrectAnswer,
    bool HasNextRound,
    bool HasWarmup,
    bool HasTiebreakExtract,
    IReadOnlyList<TeamMemberDto> Losers,
    string? EliminatedPseudo,
    VoicesSettings Settings,
    bool CanEditSettings);

public sealed record VoicesPlayerStateDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    bool Participant,
    string? MyAnswer,
    bool TimerStarted,
    string? CorrectAnswer,
    bool? MyValidated,
    IReadOnlyList<string> Losers,
    string? EliminatedPseudo);

public sealed record GeoPointDto(double Lat, double Lon);

public sealed record GeoPlayerDto(string Id, string Pseudo, bool Placed, GeoPointDto? Guess, double? DistanceKm, int? Points);

public sealed record GeoHostDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    string? CityName,
    /// <summary>Position de la ville : seulement à la révélation.</summary>
    GeoPointDto? Target,
    IReadOnlyList<GeoPlayerDto> Players,
    bool HasNextRound,
    IReadOnlyList<TeamMemberDto> Losers,
    string? EliminatedPseudo,
    GeoSettings Settings,
    bool CanEditSettings);

public sealed record GeoPlayerStateDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    bool Participant,
    string? CityName,
    GeoPointDto? MyGuess,
    GeoPointDto? Target,
    double? MyDistanceKm,
    int? MyPoints,
    IReadOnlyList<string> Losers,
    string? EliminatedPseudo);

/// <summary>
/// Un événement à l'écran. L'image passe par une adresse neutre (numéro dans la manche) :
/// le nom du fichier pourrait trahir la date.
/// </summary>
public sealed record ChronoEventDto(int Id, string Label, int? Year, string? Emoji, string? ImageUrl);

public sealed record ChronoPlayerResultDto(string Id, string Pseudo, bool Submitted, int? Good);

public sealed record ChronoHostDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    /// <summary>Pendant la manche : ordre d'affichage, sans les années. À la correction : bon ordre, avec les années.</summary>
    IReadOnlyList<ChronoEventDto> Events,
    IReadOnlyList<ChronoPlayerResultDto> Players,
    bool HasNextRound,
    IReadOnlyList<TeamMemberDto> Losers,
    string? EliminatedPseudo,
    ChronoSettings Settings,
    bool CanEditSettings);

public sealed record ChronoPlayerStateDto(
    int Round,
    int RoundsTotal,
    bool IsWarmup,
    bool IsTieBreak,
    bool Participant,
    /// <summary>Événements dans l'ordre d'affichage (années seulement à la correction).</summary>
    IReadOnlyList<ChronoEventDto> Events,
    IReadOnlyList<int>? MyOrder,
    IReadOnlyList<int>? CorrectOrder,
    int? MyGood,
    IReadOnlyList<string> Losers,
    string? EliminatedPseudo);

public sealed record HostPlayerDto(string Id, string Pseudo, bool Connected, bool HasAnswered, bool Eliminated);

public sealed record HostStateDto(
    bool HasGame,
    string? Code,
    string? JoinUrl,
    string? ContentTitle,
    string? ContentError,
    string Phase,
    IReadOnlyList<HostPlayerDto> Players,
    QuestionDto? Question,
    int? CorrectAnswer,
    int[]? Distribution,
    int AnswersCount,
    TimerDto? Timer,
    bool HasNextQuestion,
    bool ScoresVisible,
    IReadOnlyList<RankingEntry>? Ranking,
    IReadOnlyList<TeamDto> Teams,
    TurnDto? Turn,
    string? Word,
    int WordsLeft,
    bool AllTurnsDone,
    FlagsHostDto? Flags,
    VoicesHostDto? Voices,
    GeoHostDto? Geo,
    ChronoHostDto? Chrono);

public sealed record PlayerStateDto(
    bool Joined,
    string? Code,
    string? PlayerId,
    string? Pseudo,
    string Phase,
    QuestionDto? Question,
    int? MyAnswer,
    int? CorrectAnswer,
    TimerDto? Timer,
    bool ScoresVisible,
    IReadOnlyList<RankingEntry>? Ranking,
    TeamDto? MyTeam,
    TurnDto? Turn,
    /// <summary>"giver", "guesser" ou "spectator" pendant un tour de Synonymes.</summary>
    string? Role,
    /// <summary>Le mot à faire deviner : envoyé uniquement au joueur qui fait deviner.</summary>
    string? Word,
    bool Eliminated,
    FlagsPlayerStateDto? Flags,
    VoicesPlayerStateDto? Voices,
    GeoPlayerStateDto? Geo,
    ChronoPlayerStateDto? Chrono);

public sealed record JoinResult(bool Ok, string? PlayerId, string? Error);
