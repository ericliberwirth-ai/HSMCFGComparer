using HSMCFGComparer.Services;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Test T6: translation of all five edit step patterns and of an unknown text.
/// </summary>
public class EditStepTranslatorTests
{
    [Theory]
    [InlineData("Insert Edge from [\"x = x - y\"] to [\"x != y\"] in flow chart",
                "Es fehlt eine Verbindung von „x = x - y“ nach „x != y“.")]
    [InlineData("Insert Node [\"return x\"] into flow chart",
                "Es fehlt ein Element „return x“.")]
    [InlineData("Insert Node [\"return x\"]_ID_7 into flow chart",
                "Es fehlt ein Element „return x“.")]
    [InlineData("Relabel Node [\"x > y\"] to [\"x < y\"] in flow chart",
                "Die Beschriftung „x > y“ sollte „x < y“ lauten.")]
    [InlineData("Delete Edge from [\"Start\"] to [\"End\"] in flow chart",
                "Die Verbindung von „Start“ nach „End“ ist überflüssig.")]
    [InlineData("Delete Node [\"sum = 0\"] from flow chart",
                "Das Element „sum = 0“ ist überflüssig.")]
    [InlineData("Something completely different",
                "Something completely different")]
    public void T6_Translate(string editStep, string expected)
    {
        Assert.Equal(expected, EditStepTranslator.Translate(editStep));
    }

    [Fact]
    public void T6_GetMentionedTexts()
    {
        Assert.Equal(new[] { "a", "b" },
            EditStepTranslator.GetMentionedTexts("Insert Edge from [\"a\"] to [\"b\"] in flow chart"));
        Assert.Empty(EditStepTranslator.GetMentionedTexts("unknown"));
    }
}
