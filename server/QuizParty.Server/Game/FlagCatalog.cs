namespace QuizParty.Server.Game;

/// <summary>
/// Les drapeaux nationaux utilisés par l'épreuve : 193 membres de l'ONU + Vatican + Palestine.
/// Les images correspondantes sont dans client/public/flags/{code}.svg (paquet flag-icons, licence MIT).
/// </summary>
public static class FlagCatalog
{
    public static readonly IReadOnlyList<string> Codes =
    [
        "af", "al", "dz", "ad", "ao", "ag", "ar", "am", "au", "at", "az", "bs", "bh", "bd", "bb", "by", "be", "bz",
        "bj", "bt", "bo", "ba", "bw", "br", "bn", "bg", "bf", "bi", "cv", "kh", "cm", "ca", "cf", "td", "cl", "cn",
        "co", "km", "cg", "cd", "cr", "ci", "hr", "cu", "cy", "cz", "dk", "dj", "dm", "do", "ec", "eg", "sv", "gq",
        "er", "ee", "sz", "et", "fj", "fi", "fr", "ga", "gm", "ge", "de", "gh", "gr", "gd", "gt", "gn", "gw", "gy",
        "ht", "hn", "hu", "is", "in", "id", "ir", "iq", "ie", "il", "it", "jm", "jp", "jo", "kz", "ke", "ki", "kp",
        "kr", "kw", "kg", "la", "lv", "lb", "ls", "lr", "ly", "li", "lt", "lu", "mg", "mw", "my", "mv", "ml", "mt",
        "mh", "mr", "mu", "mx", "fm", "md", "mc", "mn", "me", "ma", "mz", "mm", "na", "nr", "np", "nl", "nz", "ni",
        "ne", "ng", "mk", "no", "om", "pk", "pw", "pa", "pg", "py", "pe", "ph", "pl", "pt", "qa", "ro", "ru", "rw",
        "kn", "lc", "vc", "ws", "sm", "st", "sa", "sn", "rs", "sc", "sl", "sg", "sk", "si", "sb", "so", "za", "ss",
        "es", "lk", "sd", "sr", "se", "ch", "sy", "tj", "tz", "th", "tl", "tg", "to", "tt", "tn", "tr", "tm", "tv",
        "ug", "ua", "ae", "gb", "us", "uy", "uz", "vu", "ve", "vn", "ye", "zm", "zw", "va", "ps",
    ];

    /// <summary>
    /// Drapeaux quasi identiques : jamais ensemble en manche 1 et au tour de chauffe,
    /// mais mis volontairement ensemble à partir de la manche 2 pour corser l'épreuve.
    /// </summary>
    private static readonly string[][] NearIdentical =
    [
        ["id", "mc"], // Indonésie / Monaco
        ["td", "ro"], // Tchad / Roumanie
        ["nl", "lu"], // Pays-Bas / Luxembourg
    ];

    /// <summary>
    /// Drapeaux qui se ressemblent : utilisés en priorité comme pièges dans la grille.
    /// </summary>
    private static readonly string[][] Lookalikes =
    [
        ["ie", "ci", "it", "mx"],
        ["ml", "gn", "sn", "cm"],
        ["ru", "sk", "si", "rs"],
        ["co", "ec", "ve"],
        ["au", "nz"],
        ["no", "is", "dk", "fi", "se"],
        ["qa", "bh"],
        ["ye", "eg", "sy", "iq"],
        ["hu", "bg", "tj", "ir"],
        ["at", "lv", "lb"],
        ["ni", "hn", "sv", "gt", "ar"],
        ["ae", "kw", "jo", "ps", "sd"],
        ["ht", "li"],
        ["be", "de"],
        ["fr", "nl", "ru"],
        ["ne", "in"],
        ["cu", "uy", "gr"],
        ["lt", "bo", "gh", "et"],
        ["my", "us", "lr"],
        ["pl", "id", "mc"],
        ["ch", "to", "dk"],
        ["cd", "tz"],
    ];

    /// <summary>Codes à ne pas mettre dans la même manche que <paramref name="code"/> (lui compris).</summary>
    public static IEnumerable<string> ConflictsWith(string code) =>
        NearIdentical.Where(g => g.Contains(code)).SelectMany(g => g).Append(code).Distinct();

    public static IEnumerable<string> TwinsOf(string code) =>
        NearIdentical.Where(g => g.Contains(code)).SelectMany(g => g).Where(c => c != code).Distinct();

    /// <summary>
    /// Paires très difficiles à distinguer en un coup d'œil : en manche 2 et suivantes, un drapeau de la paire
    /// est à retrouver et son jumeau est caché à côté dans la grille.
    /// </summary>
    public static readonly IReadOnlyList<string[]> HardPairs =
    [
        .. NearIdentical,
        ["ie", "ci"], ["ml", "gn"], ["ml", "sn"], ["au", "nz"], ["qa", "bh"], ["co", "ec"], ["no", "is"],
        ["at", "lv"], ["sk", "si"], ["ht", "li"], ["in", "ne"], ["ru", "rs"], ["cm", "sn"], ["bo", "gh"],
        ["sv", "ni"], ["kw", "ae"], ["dk", "ch"], ["se", "fi"],
    ];

    /// <summary>Drapeaux qui ont au moins un sosie : tirés en priorité dans les manches difficiles.</summary>
    public static readonly IReadOnlySet<string> Confusable =
        NearIdentical.Concat(Lookalikes).Concat(HardPairs).SelectMany(g => g).ToHashSet();

    public static IEnumerable<string> LookalikesOf(string code) =>
        Lookalikes.Where(g => g.Contains(code)).SelectMany(g => g).Where(c => c != code).Distinct();
}
