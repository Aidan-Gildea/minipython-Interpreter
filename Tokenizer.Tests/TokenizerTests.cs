namespace Tokenizer.Tests;

/*
Tests for the lexer. What they expect comes from the spec (spec/Mini-Python-Reference-v2.pdf),
in the sections "Lines and indentation", "Tokens" and "Lexical errors".

>> Run them:  cd Tokenizer.Tests && dotnet test
>> Expected tokens are written the way the spec prints them, without LINE:COL: "NAME x", "INT 42", "PLUS +".
   NEWLINE, INDENT, DEDENT and EOF print no text.
>> The tests with Skip are things the lexer does not do yet. To work on one, delete its (Skip = "..."),
   watch it fail, then change the lexer until it passes.
*/

public class TokenizerTests
{
    // ---------------------- helpers ----------------------

    private static List<Token> Lex(string source, string system = "unix")
    {
        return new MinipythonTokenizer(source, system).Tokenize();
    }

    // one token, the way the spec prints it
    private static string Show(Token token)
    {
        if(token.Type is TokenTypes.NEWLINE or TokenTypes.INDENT or TokenTypes.DEDENT or TokenTypes.EOF)
        {
            return token.Type.ToString();
        }
        return $"{token.Type} {token.Text}";
    }

    // the whole program makes exactly these tokens
    private static void AssertTokens(string source, params string[] expected)
    {
        Assert.Equal(expected, Lex(source).Select(Show));
    }

    // the lexer refuses the program: it stops at a CATCHALL, which is the last token
    private static void AssertRefused(string source)
    {
        Assert.Equal(TokenTypes.CATCHALL, Lex(source)[^1].Type);
    }


    // ---------------------- names and keywords ----------------------

    [Theory]
    [InlineData("x")]
    [InlineData("count")]
    [InlineData("Count")]
    [InlineData("my_var")]
    [InlineData("x1")]
    [InlineData("a_1_b")]
    [InlineData("print")]  // a function's name, not a keyword
    [InlineData("nota")]   // starts with a keyword
    [InlineData("iffy")]
    [InlineData("If")]     // upper and lower case are different
    [InlineData("true")]
    public void Name(string name)
    {
        AssertTokens(name, $"NAME {name}", "NEWLINE", "EOF");
    }

    [Theory]
    [InlineData("False")]
    [InlineData("None")]
    [InlineData("True")]
    [InlineData("and")]
    [InlineData("as")]
    [InlineData("assert")]
    [InlineData("async")]
    [InlineData("await")]
    [InlineData("break")]
    [InlineData("class")]
    [InlineData("continue")]
    [InlineData("def")]
    [InlineData("del")]
    [InlineData("elif")]
    [InlineData("else")]
    [InlineData("except")]
    [InlineData("finally")]
    [InlineData("for")]
    [InlineData("from")]
    [InlineData("global")]
    [InlineData("if")]
    [InlineData("import")]
    [InlineData("in")]
    [InlineData("is")]
    [InlineData("lambda")]
    [InlineData("nonlocal")]
    [InlineData("not")]
    [InlineData("or")]
    [InlineData("pass")]
    [InlineData("raise")]
    [InlineData("return")]
    [InlineData("try")]
    [InlineData("while")]
    [InlineData("with")]
    [InlineData("yield")]
    public void Keyword(string word)
    {
        AssertTokens(word, $"KEYWORD {word}", "NEWLINE", "EOF");
    }

    [Theory]
    [InlineData("__name__")]
    [InlineData("__x")]
    public void NameStartingWithTwoUnderscores_IsRefused(string source)
    {
        AssertRefused(source);
    }


    // ---------------------- numbers ----------------------

    [Theory]
    [InlineData("0")]
    [InlineData("7")]
    [InlineData("10")]
    [InlineData("2026")]
    [InlineData("123456789012345678901234567890")] // no size limit
    public void Int(string number)
    {
        AssertTokens(number, $"INT {number}", "NEWLINE", "EOF");
    }

    [Fact]
    public void NegativeNumber_IsMinusThenInt()
    {
        AssertTokens("-7", "MINUS -", "INT 7", "NEWLINE", "EOF");
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("1_000")]
    public void OtherNumberForms_AreRefused(string source)
    {
        AssertRefused(source);
    }


    // ---------------------- operators and punctuation ----------------------

    [Theory]
    [InlineData("+", "PLUS")]
    [InlineData("-", "MINUS")]
    [InlineData("*", "STAR")]
    [InlineData("//", "DOUBLESLASH")]
    [InlineData("%", "PERCENT")]
    [InlineData("**", "DOUBLESTAR")]
    [InlineData("==", "EQEQUAL")]
    [InlineData("!=", "NOTEQUAL")]
    [InlineData("<", "LESS")]
    [InlineData("<=", "LESSEQUAL")]
    [InlineData(">", "GREATER")]
    [InlineData(">=", "GREATEREQUAL")]
    [InlineData("=", "EQUAL")]
    [InlineData("(", "LPAR")]
    [InlineData(")", "RPAR")]
    [InlineData(",", "COMMA")]
    [InlineData(":", "COLON")]
    public void Operator(string sign, string kind)
    {
        // with and without spaces: the tokens are the same
        AssertTokens($"a {sign} b", "NAME a", $"{kind} {sign}", "NAME b", "NEWLINE", "EOF");
        AssertTokens($"a{sign}b", "NAME a", $"{kind} {sign}", "NAME b", "NEWLINE", "EOF");
    }

    [Fact]
    public void LongestOperatorWins()
    {
        AssertTokens("a***b", "NAME a", "DOUBLESTAR **", "STAR *", "NAME b", "NEWLINE", "EOF");
    }

    [Fact]
    public void SpaceSplitsAnOperator()
    {
        AssertTokens("a * * b", "NAME a", "STAR *", "STAR *", "NAME b", "NEWLINE", "EOF");
    }

    // matching parentheses is the parser's job
    [Fact]
    public void UnmatchedRightParenthesis_IsNotALexicalError()
    {
        AssertTokens("x)", "NAME x", "RPAR )", "NEWLINE", "EOF");
    }

    [Theory]
    [InlineData("a / b")]
    [InlineData("!a")]
    [InlineData("a & b")]
    [InlineData("~a")]
    [InlineData("a.b")]
    [InlineData("a[0]")]
    [InlineData("a\\")]      // a backslash outside a string
    [InlineData("caf\u00e9")] // outside ASCII
    public void UnknownCharacter_IsRefused(string source)
    {
        AssertRefused(source);
    }

    [Fact]
    public void TokensBeforeAnError_AreKept_AndNothingComesAfterIt()
    {
        List<Token> tokens = Lex("a / b");

        Assert.Equal([TokenTypes.NAME, TokenTypes.CATCHALL], tokens.Select(t => t.Type));
    }


    // ---------------------- lines ----------------------

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("\n\n\n")]
    public void EmptyProgram_IsJustEOF(string source)
    {
        AssertTokens(source, "EOF");
    }

    [Theory]
    [InlineData("x = 1\n")]
    [InlineData("x = 1")] // the last line may come without a line end
    public void Statement_EndsWithNEWLINE(string source)
    {
        AssertTokens(source, "NAME x", "EQUAL =", "INT 1", "NEWLINE", "EOF");
    }

    [Fact]
    public void BlankLines_MakeNoTokens()
    {
        AssertTokens("\na\n\n\nb\n", "NAME a", "NEWLINE", "NAME b", "NEWLINE", "EOF");
    }

    [Fact]
    public void WindowsLineEnds_MakeTheSameTokens()
    {
        string source = "while a:\n    b\nc\n";

        Assert.Equal(Lex(source).Select(Show), Lex(source.Replace("\n", "\r\n"), "windows").Select(Show));
    }

    [Fact]
    public void CarriageReturnWithoutLineFeed_IsRefused()
    {
        Assert.Equal(TokenTypes.CATCHALL, Lex("a\rb", "windows")[^1].Type);
    }

    [Fact]
    public void UnknownSystem_Throws()
    {
        Assert.Throws<ArgumentException>(() => new MinipythonTokenizer("x", "mac"));
    }


    // ---------------------- indentation ----------------------

    [Theory]
    [InlineData(" ")]
    [InlineData("  ")]
    [InlineData("    ")]
    public void Block_StartsWithINDENT_EndsWithDEDENT(string indent)
    {
        AssertTokens($"if a:\n{indent}b\n{indent}c\nd\n",
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "NAME b", "NEWLINE",
            "NAME c", "NEWLINE",
            "DEDENT", "NAME d", "NEWLINE",
            "EOF");
    }

    [Fact]
    public void TwoBlocksEndingTogether_MakeTwoDEDENTs()
    {
        AssertTokens("if a:\n  if b:\n      c\nd\n",
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "KEYWORD if", "NAME b", "COLON :", "NEWLINE",
            "INDENT", "NAME c", "NEWLINE",
            "DEDENT", "DEDENT", "NAME d", "NEWLINE",
            "EOF");
    }

    [Fact]
    public void InnerBlockEnding_MakesOneDEDENT()
    {
        AssertTokens("if a:\n  if b:\n    c\n  d\ne\n",
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "KEYWORD if", "NAME b", "COLON :", "NEWLINE",
            "INDENT", "NAME c", "NEWLINE",
            "DEDENT", "NAME d", "NEWLINE",
            "DEDENT", "NAME e", "NEWLINE",
            "EOF");
    }

    // indenting the first statement is wrong, but the parser is the one that refuses it
    [Fact]
    public void IndentedFirstStatement_StartsWithINDENT()
    {
        Assert.Equal(TokenTypes.INDENT, Lex("  x = 1\n")[0].Type);
    }


    // ---------------------- a whole program ----------------------

    [Fact]
    public void Function()
    {
        AssertTokens(
            "def gcd(a, b):\n" +
            "    while b != 0:\n" +
            "        t = b\n" +
            "        b = a % b\n" +
            "        a = t\n" +
            "    return a\n" +
            "n = gcd(48, 18)\n",
            "KEYWORD def", "NAME gcd", "LPAR (", "NAME a", "COMMA ,", "NAME b", "RPAR )", "COLON :", "NEWLINE",
            "INDENT", "KEYWORD while", "NAME b", "NOTEQUAL !=", "INT 0", "COLON :", "NEWLINE",
            "INDENT", "NAME t", "EQUAL =", "NAME b", "NEWLINE",
            "NAME b", "EQUAL =", "NAME a", "PERCENT %", "NAME b", "NEWLINE",
            "NAME a", "EQUAL =", "NAME t", "NEWLINE",
            "DEDENT", "KEYWORD return", "NAME a", "NEWLINE",
            "DEDENT", "NAME n", "EQUAL =", "NAME gcd", "LPAR (", "INT 48", "COMMA ,", "INT 18", "RPAR )", "NEWLINE",
            "EOF");
    }


    // =====================================================================
    //                            NOT WORKING YET
    // =====================================================================

    // ---------------------- layout ----------------------

    [Theory(Skip = "the lexer makes no DEDENT for blocks still open at the end of the file")]
    [InlineData("if a:\n    b\n")]
    [InlineData("if a:\n    b")]
    public void EndOfFile_ClosesOpenBlocks(string source)
    {
        AssertTokens(source,
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "NAME b", "NEWLINE",
            "DEDENT", "EOF");
    }

    [Theory(Skip = "the lexer makes INDENT and DEDENT for blank lines too")]
    [InlineData("if a:\n    b\n\n    c\nd\n")]         // an empty line in a block
    [InlineData("if a:\n    b\n        \n    c\nd\n")] // a line of only spaces
    public void BlankLine_DoesNotChangeTheIndentation(string source)
    {
        AssertTokens(source,
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "NAME b", "NEWLINE",
            "NAME c", "NEWLINE",
            "DEDENT", "NAME d", "NEWLINE",
            "EOF");
    }

    [Fact(Skip = "the lexer accepts a line that lines up with no enclosing statement")]
    public void LineThatLinesUpWithNothing_IsRefused()
    {
        AssertRefused("if a:\n        b\n    c\n");
    }

    // ---------------------- comments ----------------------

    [Theory(Skip = "the lexer makes COMMENT tokens: a comment should make none")]
    [InlineData("x # a comment\n")]
    [InlineData("x# a comment")]
    [InlineData("# a comment\nx\n")]
    [InlineData("x\n# a comment\n")]
    [InlineData("x\n#")]
    public void Comment_MakesNoToken(string source)
    {
        AssertTokens(source, "NAME x", "NEWLINE", "EOF");
    }

    [Fact(Skip = "the lexer makes COMMENT tokens, and INDENT and DEDENT for the comment's line")]
    public void CommentLine_DoesNotChangeTheIndentation()
    {
        AssertTokens("if a:\n    b\n# at the left edge\n    c\nd\n",
            "KEYWORD if", "NAME a", "COLON :", "NEWLINE",
            "INDENT", "NAME b", "NEWLINE",
            "NAME c", "NEWLINE",
            "DEDENT", "NAME d", "NEWLINE",
            "EOF");
    }

    // ---------------------- strings ----------------------

    // the token's text keeps the quotes and the escapes as they are written
    [Theory(Skip = "the lexer has no STRING tokens")]
    [InlineData("\"hello\"")]
    [InlineData("'hello'")]
    [InlineData("\"\"")]              // ""
    [InlineData("''")]                // ''
    [InlineData("\"it's\"")]          // the other quote inside
    [InlineData("'a \"word\"'")]
    [InlineData("\"# no comment\"")]
    [InlineData("\"a\\nb\\tc\"")]     // the five escapes: \n \t \\ \" \'
    [InlineData("\"back\\\\slash\"")]
    [InlineData("\"a \\\"word\\\"\"")]
    [InlineData("'it\\'s'")]
    public void String(string text)
    {
        AssertTokens(text, $"STRING {text}", "NEWLINE", "EOF");
    }

    // The lexer refuses every string for now, so these pass already. They matter once it reads strings.
    [Theory]
    [InlineData("\"abc")]             // never closed
    [InlineData("\"abc\nx\"")]        // not closed on its line
    [InlineData("\"abc'")]            // closed with the wrong quote
    [InlineData("\"\\q\"")]           // not one of the five escapes
    [InlineData("\"\"\"abc\"\"\"")]   // three quotes
    [InlineData("\"caf\u00e9\"")]     // outside ASCII
    [InlineData("\"a\tb\"")]          // a real tab
    public void BadString_IsRefused(string source)
    {
        AssertRefused(source);
    }

    // ---------------------- names, numbers, operators, characters ----------------------

    [Theory(Skip = "the lexer refuses a name that starts with '_'")]
    [InlineData("_")]
    [InlineData("_x")]
    [InlineData("_1")]
    public void NameStartingWithOneUnderscore(string name)
    {
        AssertTokens(name, $"NAME {name}", "NEWLINE", "EOF");
    }

    [Theory(Skip = "the lexer accepts a 0 in front of a number")]
    [InlineData("007")]
    [InlineData("00")]
    public void ZeroInFrontOfANumber_IsRefused(string source)
    {
        AssertRefused(source);
    }

    [Theory(Skip = "the lexer splits a number that runs into a word into two tokens")]
    [InlineData("1and 2")]
    [InlineData("2x")]
    [InlineData("0x1F")]
    public void NumberThatRunsIntoAWord_IsRefused(string source)
    {
        AssertRefused(source);
    }

    [Theory(Skip = "the lexer splits these into two tokens")]
    [InlineData("a += 1")]
    [InlineData("a -= 1")]
    [InlineData("a *= 1")]
    [InlineData("a //= 1")]
    [InlineData("a %= 1")]
    [InlineData("a **= 1")]
    [InlineData("a << b")]
    [InlineData("a >> b")]
    [InlineData("a -> b")]
    public void PythonOnlyOperator_IsRefused(string source)
    {
        AssertRefused(source);
    }

    [Fact(Skip = "the lexer skips ';'")]
    public void Semicolon_IsRefused()
    {
        AssertRefused("a; b");
    }

    [Theory(Skip = "the lexer treats a tab as a space")]
    [InlineData("a\t= 1")]
    [InlineData("if a:\n\tb\n")]
    [InlineData("a # tab\there")]
    public void Tab_IsRefused(string source)
    {
        AssertRefused(source);
    }

    [Fact(Skip = "the lexer accepts any character in a comment")]
    public void NonASCIIInAComment_IsRefused()
    {
        AssertRefused("x # caf\u00e9");
    }

    // ---------------------- the example in the spec, under "Kinds of tokens" ----------------------

    [Fact(Skip = "needs comments that make no tokens")]
    public void SpecExample()
    {
        AssertTokens("if True:\n    x = 1   # a comment\n\nprint(x)\n",
            "KEYWORD if", "KEYWORD True", "COLON :", "NEWLINE",
            "INDENT", "NAME x", "EQUAL =", "INT 1", "NEWLINE",
            "DEDENT", "NAME print", "LPAR (", "NAME x", "RPAR )", "NEWLINE",
            "EOF");
    }
}
