// SignStyleTextTests.cs - The exact texts of a pool sign's style: stored form, problems, rich text for sign and menu

using System.Collections.Generic;
using NUnit.Framework;
using WaterAndTarPools.Signs;

namespace WaterAndTarPools.Tests.Unit;

/// <summary>
///     The exact texts of a pool sign's style (SignStyle): the stored form, what is reported when a stored text is
///     wrong, and the rich text for the sign and for the menu.
/// </summary>
[TestFixture]
public class SignStyleTextTests
{
    private const string DefaultText = "v1|font=|size=0|b=0|i=0|u=0|s=0|up=0|al=c|col=%23FFFFFF|sp=0|lc=";

    private static SignStyle Everything()
    {
        var s = new SignStyle
        {
            Font = "Norse|Bold=x",
            Size = 4.5f,
            Bold = true,
            Italic = true,
            Underline = true,
            Strike = true,
            Upper = true,
            Align = 'r',
            Color = "#112233",
            Spacing = 7.5f
        };
        s.Letters[0] = "#FF0000";
        s.Letters[3] = "#00FF00";
        return s;
    }

    private static List<string> ProblemsOf(string text)
    {
        var problems = new List<string>();
        SignStyle.Parse(text, problems);
        return problems;
    }

    [Test]
    public void Serialize_TheDefaultStyle()
    {
        Assert.That(new SignStyle().Serialize(), Is.EqualTo(DefaultText));
    }

    [Test]
    public void Serialize_EveryValue()
    {
        Assert.That(Everything().Serialize(),
            Is.EqualTo("v1|font=Norse%7CBold%3Dx|size=4.5|b=1|i=1|u=1|s=1|up=1|al=r|col=%23112233|sp=7.5|" +
                       "lc=0%3A%23FF0000%2C3%3A%2300FF00"));
    }

    [Test]
    public void Serialize_RoundsNumbers_AndAMissingFontIsEmpty()
    {
        var s = new SignStyle { Size = 1.23456f, Spacing = -2.98765f, Font = null };
        Assert.That(s.Serialize(),
            Is.EqualTo("v1|font=|size=1.235|b=0|i=0|u=0|s=0|up=0|al=c|col=%23FFFFFF|sp=-2.988|lc="));
    }

    [Test]
    public void ToString_IsTheStoredForm()
    {
        Assert.That(Everything().ToString(), Is.EqualTo(Everything().Serialize()));
    }

    [Test]
    public void Clone_HasEveryValue()
    {
        Assert.That(Everything().Clone().Serialize(), Is.EqualTo(Everything().Serialize()));
    }

    [Test]
    public void Parse_ReadsBackWhatWasStored()
    {
        Assert.That(SignStyle.Parse(Everything().Serialize()).Serialize(), Is.EqualTo(Everything().Serialize()));
    }

    [TestCase("b", "b=1")]
    [TestCase("i", "i=1")]
    [TestCase("u", "u=1")]
    [TestCase("s", "s=1")]
    [TestCase("up", "up=1")]
    public void Parse_EveryFlagIsItsOwn(string flag, string stored)
    {
        string text = SignStyle.Parse("v1|" + flag + "=1").Serialize();
        Assert.That(text, Is.EqualTo(DefaultText.Replace("|" + flag + "=0", "|" + stored)));
    }

    [TestCase("l", 'l')]
    [TestCase("r", 'r')]
    [TestCase("c", 'c')]
    [TestCase("x", 'c')]
    [TestCase("", 'c')]
    public void Parse_Alignment(string stored, char align)
    {
        Assert.That(SignStyle.Parse("v1|al=" + stored).Align, Is.EqualTo(align));
    }

    [Test]
    public void Parse_OnlyTheFirstEqualsSignSeparates()
    {
        Assert.That(SignStyle.Parse("v1|font=a=b").Font, Is.EqualTo("a=b"));
    }

    [Test]
    public void Parse_SaysExactlyWhatWasWrong()
    {
        string[] expected =
        {
            "bad number for 'size': 'abc'", "bad colour '#GGGGGG'", "bad letter colour 'x:#FF0000'",
            "bad letter colour '2:nope'", "unknown key 'what'", "bad part 'broken'", "bad part '=5'"
        };
        Assert.That(ProblemsOf("v1|size=abc|col=#GGGGGG|lc=x:#FF0000,2:nope,4:#0F0|what=1|broken|=5"),
            Is.EqualTo(expected));
    }

    [TestCase("size=3", "no version tag")]
    [TestCase("v1|lc=-1:#FFFFFF", "bad letter colour '-1:#FFFFFF'")]
    [TestCase("v1|lc=:#FFFFFF", "bad letter colour ':#FFFFFF'")]
    [TestCase("v1|lc=5", "bad letter colour '5'")]
    [TestCase("v1|sp=wide", "bad number for 'sp': 'wide'")]
    public void Parse_OneProblem(string text, string problem)
    {
        Assert.That(ProblemsOf(text), Is.EqualTo(new[] { problem }));
    }

    [TestCase("v1|lc=")]
    [TestCase("v1|lc=0:#FFF")]
    [TestCase("v1|size=2")]
    public void Parse_NoProblem(string text)
    {
        Assert.That(ProblemsOf(text), Is.Empty);
    }

    [Test]
    public void Clamp_RepairsEveryValue()
    {
        var s = new SignStyle { Font = null, Align = 'q', Color = null, Size = 0.2f, Spacing = 80f };
        s.Clamp();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(s.Font, Is.Empty);
            Assert.That(s.Align, Is.EqualTo('c'));
            Assert.That(s.Color, Is.EqualTo("#FFFFFF"));
            Assert.That(s.Size, Is.EqualTo(SignStyle.MinSize));
            Assert.That(s.Spacing, Is.EqualTo(50f));
        }
    }

    [TestCase('l')]
    [TestCase('r')]
    public void Clamp_KeepsAGoodStyle(char align)
    {
        var s = new SignStyle { Font = "Norse", Align = align, Color = "#abcdef", Size = 3f, Spacing = 4f };
        s.Clamp();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(s.Font, Is.EqualTo("Norse"));
            Assert.That(s.Align, Is.EqualTo(align));
            Assert.That(s.Color, Is.EqualTo("#ABCDEF"));
            Assert.That(s.Size, Is.EqualTo(3f));
            Assert.That(s.Spacing, Is.EqualTo(4f));
        }
    }

    [Test]
    public void Render_EveryValue()
    {
        Assert.That(Everything().Render("Abcd"),
            Is.EqualTo("<align=right><cspace=0.075em><b><i><u><s><uppercase><color=#112233>" +
                       "<color=#FF0000>A</color>bc<color=#00FF00>d</color></color>"));
    }

    [Test]
    public void Render_LeftAligned_ALetterInTheBaseColourHasNoTag()
    {
        var s = new SignStyle { Align = 'l' };
        s.Letters[0] = "#FFFFFF";
        Assert.That(s.Render("ab"), Is.EqualTo("<align=left><color=#FFFFFF>ab</color>"));
    }

    [Test]
    public void Render_Brackets_AndAnEmojiWithItsFont()
    {
        Assert.That(new SignStyle().Render("<\U0001F41F>", "Emo"),
            Is.EqualTo("<align=center><color=#FFFFFF><noparse><</noparse><font=\"Emo\">\U0001F41F</font>" +
                       "<noparse>></noparse></color>"));
    }

    [Test]
    public void RenderForUi_EveryValue()
    {
        Assert.That(Everything().RenderForUi("ab<>"),
            Is.EqualTo("<b><i><u><s><color=#112233><color=#FF0000>A</color>B\u2039<color=#00FF00>\u203a</color>" +
                       "</color></s></u></i></b>"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RenderForUi_WithoutAName_IsAnEmptyLine(bool upper)
    {
        Assert.That(new SignStyle { Upper = upper }.RenderForUi(null), Is.EqualTo("<color=#FFFFFF></color>"));
    }

    [Test]
    public void RenderForUi_PlainName_KeepsItsLetters()
    {
        Assert.That(new SignStyle().RenderForUi("Pool"), Is.EqualTo("<color=#FFFFFF>Pool</color>"));
    }

    [Test]
    public void Gradient_MixesEveryChannel()
    {
        var s = new SignStyle();
        int count = s.Gradient(1, 5, "#000000", "#FF8040");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(count, Is.EqualTo(5));
            Assert.That(s.Letters.Keys, Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            Assert.That(s.Letters.Values,
                Is.EqualTo(new[] { "#000000", "#402010", "#804020", "#BF6030", "#FF8040" }));
        }
    }

    [Test]
    public void Gradient_OfOneLetter_IsTheFirstColour()
    {
        var s = new SignStyle();
        Assert.That(s.Gradient(0, 0, "#102030", "#FFFFFF"), Is.EqualTo(1));
        Assert.That(s.Letters[0], Is.EqualTo("#102030"));
    }

    [TestCase(-1, 2, "#000000", "#FFFFFF")]
    [TestCase(3, 2, "#000000", "#FFFFFF")]
    [TestCase(0, 2, "nope", "#FFFFFF")]
    [TestCase(0, 2, "#000000", "nope")]
    public void Gradient_BadInput_ColoursNothing(int first, int last, string from, string to)
    {
        var s = new SignStyle();
        Assert.That(s.Gradient(first, last, from, to), Is.Zero);
        Assert.That(s.Letters, Is.Empty);
    }

    [TestCase(null, 0)]
    [TestCase("", 0)]
    [TestCase("e\u0301x", 2)]
    public void SplitLetters_Count(string name, int count)
    {
        Assert.That(SignStyle.SplitLetters(name), Has.Count.EqualTo(count));
    }

    [TestCase("\u2195", true)] // up-down arrow, a symbol of the arrows block
    [TestCase("\u2190", false)] // left arrow, a mathematical sign
    [TestCase("\u00A9", false)] // copyright sign, a symbol below the arrows block
    [TestCase("\u00A9\uFE0F", true)] // the same with the emoji selector
    [TestCase("\U0001D400", false)] // a mathematical letter above the basic plane
    [TestCase("\U0001F000", true)] // the first pictograph
    public void IsEmoji_AtTheLimits(string letter, bool emoji)
    {
        Assert.That(SignStyle.IsEmoji(letter), Is.EqualTo(emoji));
    }

    [TestCase("fff", "#FFFFFF")]
    [TestCase(" #1a2b3c ", "#1A2B3C")]
    [TestCase("12", null)]
    [TestCase("1234567", null)]
    [TestCase("12345g", null)]
    [TestCase("g12345", null)]
    [TestCase("", null)]
    public void Hex_Forms(string text, string expected)
    {
        Assert.That(SignStyle.Hex(text), Is.EqualTo(expected));
    }
}
