using System.Text.Json;

namespace QuizParty.Server.Game;

/// <summary>
/// Un extrait audio de l'épreuve Voix.
/// <c>Warmup</c> : réservé au tour de chauffe. <c>Tiebreak</c> : gardé de côté pour un éventuel départage.
/// </summary>
public sealed record VoiceExtract(string File, string Answer, string[]? Accept, bool Warmup = false, bool Tiebreak = false);

public sealed record VoicesFile(List<VoiceExtract> Extracts);

/// <summary>Lecture de content/voix.json ; les fichiers audio sont dans content/voix/.</summary>
public static class VoicesContent
{
    public static readonly IReadOnlySet<string> AudioExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".m4a", ".aac", ".wav", ".ogg", ".opus", ".webm" };

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static List<VoiceExtract> Load(string jsonPath, string audioFolder)
    {
        if (!File.Exists(jsonPath))
            throw new QcmContentException($"Fichier des extraits introuvable : {Path.GetFullPath(jsonPath)}");

        VoicesFile? file;
        try
        {
            file = JsonSerializer.Deserialize<VoicesFile>(File.ReadAllText(jsonPath), Options);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (ligne {line + 1})" : "";
            throw new QcmContentException($"voix.json : JSON invalide{where} : {ex.Message}");
        }

        var extracts = file?.Extracts ?? [];
        var errors = new List<string>();
        for (var i = 0; i < extracts.Count; i++)
        {
            var e = extracts[i];
            var n = i + 1;
            if (e is null) { errors.Add($"Extrait {n} : vide."); continue; }
            if (string.IsNullOrWhiteSpace(e.Answer)) errors.Add($"Extrait {n} : \"answer\" (la personnalité) manquant.");
            if (string.IsNullOrWhiteSpace(e.File))
                errors.Add($"Extrait {n} : \"file\" manquant.");
            else if (!AudioExtensions.Contains(Path.GetExtension(e.File)))
                errors.Add($"Extrait {n} : format audio non pris en charge ({e.File}).");
            else if (!File.Exists(Path.Combine(audioFolder, e.File)))
                errors.Add($"Extrait {n} : fichier audio introuvable dans content/voix/ : {e.File}");
        }

        if (extracts.Count(e => e is { Warmup: false, Tiebreak: false }) == 0)
            errors.Add("voix.json ne contient aucun extrait pour les manches (clé \"extracts\").");
        if (errors.Count > 0) throw new QcmContentException(string.Join(Environment.NewLine, errors));
        return extracts;
    }
}
