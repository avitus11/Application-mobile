using QuizParty.Server.Game;

namespace QuizParty.Tests;

public class ChronoTests
{
    private static readonly QcmQuestion[] Questions = [new("Q", ["a", "b", "c", "d"], Answer: 0)];

    private static readonly ChronoEvent[] Events =
    [
        new("Alésia", -52),
        new("Hastings", 1066),
        new("Marignan", 1515),
        new("Bastille", 1789),
        new("Waterloo", 1815),
        new("Lune", 1969),
        new("Mur de Berlin", 1989),
        new("Euro", 2002),
    ];

    private static GameState GameReadyForChrono(int players, int seed = 5, IReadOnlyList<ChronoEvent>? events = null)
    {
        var game = new GameState("ABCD", Questions, ["mot"], new Random(seed));
        for (var i = 0; i < players; i++) game.Join("ABCD", $"J{i}", $"p{i}");
        game.NextQuestion();
        game.Reveal();
        game.NextQuestion(); // Finished
        game.StartChrono(events ?? Events);
        return game;
    }

    /// <summary>Ordre parfait de la manche en cours.</summary>
    private static int[] Perfect(GameState game) => [.. game.ChronoRound!.CorrectOrder];

    [Fact]
    public void Defaults_are_12_rounds_of_4_events()
    {
        var game = GameReadyForChrono(2);
        Assert.Equal(12, game.ChronoSettings.Rounds);
        game.StartChronoRound();
        Assert.Equal(4, game.ChronoRound!.Events.Count);
    }

    [Fact]
    public void Events_in_a_round_never_share_a_year_and_correct_order_is_chronological()
    {
        var withDuplicates = Events.Append(new ChronoEvent("Autre 1789", 1789)).Append(new ChronoEvent("Autre 1969", 1969)).ToArray();
        for (var seed = 0; seed < 30; seed++)
        {
            var game = GameReadyForChrono(2, seed, withDuplicates);
            game.StartChronoRound();
            var round = game.ChronoRound!;
            Assert.Equal(4, round.Events.Select(e => e.Year).Distinct().Count());
            var years = round.CorrectOrder.Select(i => round.Events[i].Year).ToList();
            Assert.Equal(years.OrderBy(y => y), years);
        }
    }

    [Fact]
    public void One_point_per_event_in_the_right_place()
    {
        var game = GameReadyForChrono(3);
        game.StartChronoRound();
        var perfect = Perfect(game);
        // Les deux premiers inversés : 2 bien placés sur 4.
        int[] twoRight = [perfect[1], perfect[0], perfect[2], perfect[3]];
        // Tout décalé d'un cran : 0 bien placé.
        int[] noneRight = [perfect[1], perfect[2], perfect[3], perfect[0]];

        game.SubmitChronoOrder("p0", perfect);
        game.SubmitChronoOrder("p1", twoRight);
        game.SubmitChronoOrder("p2", noneRight);
        game.EndChronoRound();

        Assert.Equal(4, game.ChronoRound!.Results["p0"]);
        Assert.Equal(2, game.ChronoRound.Results["p1"]);
        Assert.Equal(0, game.ChronoRound.Results["p2"]);
        Assert.Equal(4, game.Chrono.Scores["p0"]);
    }

    [Fact]
    public void No_validated_order_scores_zero_and_order_can_change_until_the_end()
    {
        var game = GameReadyForChrono(2);
        game.StartChronoRound();
        var perfect = Perfect(game);
        game.SubmitChronoOrder("p0", [.. perfect.Reverse()]);
        game.SubmitChronoOrder("p0", perfect);
        game.EndChronoRound();

        Assert.Equal(4, game.ChronoRound!.Results["p0"]);
        Assert.Equal(0, game.ChronoRound.Results["p1"]);
        Assert.Throws<GameException>(() => game.SubmitChronoOrder("p0", perfect));
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2 })]
    [InlineData(new[] { 0, 1, 2, 2 })]
    [InlineData(new[] { 0, 1, 2, 9 })]
    public void Invalid_orders_are_refused(int[] order)
    {
        var game = GameReadyForChrono(2);
        game.StartChronoRound();
        Assert.Throws<GameException>(() => game.SubmitChronoOrder("p0", order));
    }

    [Fact]
    public void Warmup_does_not_count()
    {
        var game = GameReadyForChrono(2);
        game.StartChronoWarmup();
        game.SubmitChronoOrder("p0", Perfect(game));
        game.EndChronoRound();
        Assert.Equal(4, game.ChronoRound!.Results["p0"]);
        Assert.Equal(0, game.Chrono.Scores["p0"]);
        game.StartChronoRound();
        Assert.Equal(1, game.ChronoRound!.Number);
    }

    [Fact]
    public void Lowest_total_is_eliminated_with_tie_break_between_tied_players()
    {
        var game = GameReadyForChrono(3);
        game.UpdateChronoSettings(game.ChronoSettings with { Rounds = 1 });
        game.StartChronoRound();
        game.SubmitChronoOrder("p0", Perfect(game));
        game.EndChronoRound();
        game.ShowChronoResults();
        Assert.Equal(2, game.Chrono.Losers.Count);

        game.StartChronoRound(); // départage entre p1 et p2
        Assert.True(game.ChronoRound!.IsTieBreak);
        Assert.Throws<GameException>(() => game.SubmitChronoOrder("p0", Perfect(game)));
        game.SubmitChronoOrder("p1", Perfect(game));
        game.EndChronoRound();
        game.ShowChronoResults();

        Assert.Equal("p2", Assert.Single(game.Chrono.Losers));
        game.EliminateChronoLoser(null);
        Assert.True(game.FindPlayer("p2")!.Eliminated);
    }
}
