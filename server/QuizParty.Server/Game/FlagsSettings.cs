namespace QuizParty.Server.Game;

/// <summary>
/// Règles de l'épreuve des drapeaux, modifiables par l'animateur entre deux manches
/// (par exemple pour ralentir le défilé si c'est trop dur).
/// </summary>
public sealed record FlagsSettings(
    double FlagSeconds = 1,
    int ShownCount = 10,
    int CorrectCount = 5,
    int MaxPicks = 5,
    int PickSeconds = 60,
    int Rounds = 3,
    bool Lookalikes = true,
    /// <summary>À partir de la manche 2 : drapeaux quasi identiques mis ensemble, défilé riche en sosies.</summary>
    bool HarderFromRound2 = true)
{
    /// <summary>La grille fait toujours 5 × 5.</summary>
    public const int GridSize = 25;

    public const double MinFlagSeconds = 0.5, MaxFlagSeconds = 5;
    public const int MinShown = 3, MaxShown = 20;
    public const int MinPickSeconds = 10, MaxPickSeconds = 180;
    public const int MinRounds = 1, MaxRounds = 5;

    /// <summary>Remet chaque valeur dans des bornes jouables et cohérentes entre elles.</summary>
    public FlagsSettings Normalized()
    {
        var shown = Math.Clamp(ShownCount, MinShown, MaxShown);
        var correct = Math.Clamp(CorrectCount, 1, Math.Min(shown, GridSize));
        return this with
        {
            FlagSeconds = Math.Round(Math.Clamp(FlagSeconds, MinFlagSeconds, MaxFlagSeconds) * 2) / 2,
            ShownCount = shown,
            CorrectCount = correct,
            MaxPicks = Math.Clamp(MaxPicks, 1, GridSize),
            PickSeconds = Math.Clamp(PickSeconds, MinPickSeconds, MaxPickSeconds),
            Rounds = Math.Clamp(Rounds, MinRounds, MaxRounds),
        };
    }
}
