using Skeyrrel.App.Text;

namespace Skeyrrel.App.Tests;

public class TextTests
{
    [Theory]
    [InlineData("سلام", true)]
    [InlineData("schön, Zürich?", true)]
    [InlineData("two\nlines", false)]   // Enter can send a chat message
    [InlineData("tab\there", false)]
    [InlineData("a (b)", false)]        // editors pair up brackets
    [InlineData("\"quoted\"", false)]
    [InlineData("😀", false)]
    public void Only_simple_text_is_typed(string text, bool expected) => Assert.Equal(expected, TextEditor.CanType(text));

    [Fact]
    public void Long_text_is_pasted() => Assert.False(TextEditor.CanType(new string('a', 201)));

    [Fact]
    public void Line_breaks_are_unified() => Assert.Equal("a\nb\nc\n", TextEditor.UnifyLines("a\r\nb\rc\n"));
}
