using QuizParty.Server.Game;

namespace QuizParty.Tests;

public class AnswerMatcherTests
{
    [Theory]
    [InlineData("Emmanuel Macron")]
    [InlineData("emmanuel macron")]
    [InlineData("MACRON")]
    [InlineData("Macrom")]
    [InlineData("  macron ! ")]
    [InlineData("c'est Emmanuel Macron")]
    [InlineData("Emanuel Macron")]
    public void Accepts_close_answers(string input) =>
        Assert.True(AnswerMatcher.IsMatch(input, "Emmanuel Macron"));

    [Theory]
    [InlineData("")]
    [InlineData("Emmanuel")]
    [InlineData("Chirac")]
    [InlineData("Nicolas Sarkozy")]
    public void Rejects_wrong_answers(string input) =>
        Assert.False(AnswerMatcher.IsMatch(input, "Emmanuel Macron"));

    [Fact]
    public void Accents_and_extra_accepted_answers()
    {
        Assert.True(AnswerMatcher.IsMatch("jean luc melenchon", "Jean-Luc Mélenchon"));
        Assert.True(AnswerMatcher.IsMatch("JCVD", "Jean-Claude Van Damme", ["JCVD"]));
        Assert.False(AnswerMatcher.IsMatch("Van", "Jean-Claude Van Damme"));
    }
}

public class VoicesTests
{
    private static readonly QcmQuestion[] Questions = [new("Q", ["a", "b", "c", "d"], Answer: 0)];

    private static readonly VoiceExtract[] Extracts =
    [
        new("chauffe.mp3", "Johnny Hallyday", null, Warmup: true),
        new("1.mp3", "Emmanuel Macron", null),
        new("2.mp3", "Zinédine Zidane", ["Zizou"]),
        new("depart.mp3", "Céline Dion", null, Tiebreak: true),
    ];

    private static GameState GameReadyForVoices(int players)
    {
        var game = new GameState("ABCD", Questions, ["mot"], new Random(3));
        for (var i = 0; i < players; i++) game.Join("ABCD", $"J{i}", $"p{i}");
        game.NextQuestion();
        game.Reveal();
        game.NextQuestion(); // Finished
        game.StartVoices(Extracts);
        return game;
    }

    private static void PlayRound(GameState game, Dictionary<string, string> answers)
    {
        game.StartVoicesRound();
        foreach (var (id, text) in answers) game.SubmitVoiceAnswer(id, text);
        game.EndVoicesAnswering();
    }

    [Fact]
    public void Rounds_follow_the_file_order_without_warmup_and_tiebreak_extracts()
    {
        var game = GameReadyForVoices(2);
        Assert.Equal(2, game.VoicesRoundsTotal);
        game.StartVoicesRound();
        Assert.Equal("1.mp3", game.VoicesRound!.Extract.File);
    }

    [Fact]
    public void Answers_are_auto_validated_and_count_once_the_host_moves_on()
    {
        var game = GameReadyForVoices(3);
        PlayRound(game, new() { ["p0"] = "macron", ["p1"] = "Chirac" });

        Assert.True(game.VoicesRound!.Validated["p0"]);
        Assert.False(game.VoicesRound.Validated["p1"]);
        Assert.False(game.VoicesRound.Validated["p2"]); // pas de réponse
        Assert.Equal(0, game.VoiceScores["p0"]); // pas encore compté : l'animateur peut corriger

        game.StartVoicesRound();
        Assert.Equal(1, game.VoiceScores["p0"]);
        Assert.Equal(0, game.VoiceScores["p1"]);
    }

    [Fact]
    public void Host_can_fix_a_validation_before_points_are_counted()
    {
        var game = GameReadyForVoices(2);
        PlayRound(game, new() { ["p0"] = "le président", ["p1"] = "macron" });
        game.ToggleVoiceAnswer("p0"); // accepté par l'animateur
        game.ToggleVoiceAnswer("p1"); // refusé par l'animateur

        PlayRound(game, []);
        Assert.Equal(1, game.VoiceScores["p0"]);
        Assert.Equal(0, game.VoiceScores["p1"]);
    }

    [Fact]
    public void Answers_can_be_changed_until_the_timer_ends_and_are_trimmed()
    {
        var game = GameReadyForVoices(2);
        game.StartVoicesRound();
        game.SubmitVoiceAnswer("p0", "Chirac");
        game.SubmitVoiceAnswer("p0", "  Macron  ");
        Assert.Equal("Macron", game.VoicesRound!.Answers["p0"]);

        game.EndVoicesAnswering();
        Assert.Throws<GameException>(() => game.SubmitVoiceAnswer("p0", "autre"));
    }

    [Fact]
    public void Warmup_extract_does_not_count()
    {
        var game = GameReadyForVoices(2);
        game.StartVoicesWarmup();
        Assert.True(game.VoicesRound!.IsWarmup);
        game.SubmitVoiceAnswer("p0", "Johnny");
        Assert.Equal("Johnny", game.VoicesRound.Answers["p0"]);
        game.EndVoicesAnswering();

        game.StartVoicesRound();
        Assert.Equal(0, game.VoiceScores["p0"]);
        Assert.Equal(1, game.VoicesRound!.Number);
    }

    [Fact]
    public void Last_player_is_eliminated_after_all_extracts()
    {
        var game = GameReadyForVoices(3);
        PlayRound(game, new() { ["p0"] = "Macron", ["p2"] = "Macron" });
        PlayRound(game, new() { ["p0"] = "Zizou", ["p2"] = "Zidane" });
        game.ShowVoicesResults();

        Assert.Equal("p1", Assert.Single(game.VoicesLosers));
        game.EliminateVoicesLoser();
        Assert.True(game.FindPlayer("p1")!.Eliminated);
    }

    [Fact]
    public void Tie_uses_a_tiebreak_extract_then_the_host_can_choose()
    {
        var game = GameReadyForVoices(3);
        PlayRound(game, new() { ["p0"] = "Macron" });
        PlayRound(game, new() { ["p0"] = "Zidane" });
        game.ShowVoicesResults();
        Assert.Equal(2, game.VoicesLosers.Count);
        Assert.Throws<GameException>(() => game.EliminateVoicesLoser());

        // Départage avec l'extrait réservé : seuls les ex æquo jouent.
        game.StartVoicesRound();
        Assert.True(game.VoicesRound!.IsTieBreak);
        Assert.DoesNotContain("p0", game.VoicesParticipants);
        game.EndVoicesAnswering(); // personne ne trouve
        game.ShowVoicesResults();
        Assert.Equal(2, game.VoicesLosers.Count);

        // Plus d'extrait de départage : l'animateur choisit parmi les derniers (et seulement parmi eux).
        Assert.Throws<GameException>(game.StartVoicesRound);
        Assert.Throws<GameException>(() => game.EliminateVoicesLoser("p0"));
        game.EliminateVoicesLoser("p2");
        Assert.True(game.FindPlayer("p2")!.Eliminated);
    }
}
