using System.Text.RegularExpressions;

namespace HSMCFGComparer.Services;

/// <summary>
/// Translates the English edit steps of CfgCompLib.GraphUtils.CalculateGED into German messages (SPEC 7.4).
/// </summary>
public static class EditStepTranslator
{
    private static readonly (Regex Pattern, Func<Match, string> Translate)[] Rules =
    [
        (new Regex("^Insert Edge from \\[\"(.*?)\"\\] to \\[\"(.*?)\"\\] in flow chart$"),
            m => $"Es fehlt eine Verbindung von „{m.Groups[1].Value}“ nach „{m.Groups[2].Value}“."),
        (new Regex("^Insert Node \\[\"(.*?)\"\\](?:_ID_\\d+)? into flow chart$"),
            m => $"Es fehlt ein Element „{m.Groups[1].Value}“."),
        (new Regex("^Relabel Node \\[\"(.*?)\"\\] to \\[\"(.*?)\"\\] in flow chart$"),
            m => $"Die Beschriftung „{m.Groups[1].Value}“ sollte „{m.Groups[2].Value}“ lauten."),
        (new Regex("^Delete Edge from \\[\"(.*?)\"\\] to \\[\"(.*?)\"\\] in flow chart$"),
            m => $"Die Verbindung von „{m.Groups[1].Value}“ nach „{m.Groups[2].Value}“ ist überflüssig."),
        (new Regex("^Delete Node \\[\"(.*?)\"\\] from flow chart$"),
            m => $"Das Element „{m.Groups[1].Value}“ ist überflüssig.")
    ];

    /// <summary>Returns the German message, or the original text for unknown patterns.</summary>
    public static string Translate(string editStep)
    {
        foreach ((Regex pattern, Func<Match, string> translate) in Rules)
        {
            Match match = pattern.Match(editStep);
            if (match.Success)
            {
                return translate(match);
            }
        }
        return editStep;
    }

    /// <summary>Returns the texts (labels) mentioned in an edit step, in order of appearance.</summary>
    public static IReadOnlyList<string> GetMentionedTexts(string editStep)
    {
        foreach ((Regex pattern, _) in Rules)
        {
            Match match = pattern.Match(editStep);
            if (match.Success)
            {
                return match.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToList();
            }
        }
        return [];
    }
}
