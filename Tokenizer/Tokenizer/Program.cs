using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

/* 
---------------------------------------------------------
Strat: 
>> convert text to queue
>> dequeue
>> switch on that character
>> pass to machine specifically for NAME or for INT or whatever based off of the first character
>> consume the whole thing, return a token and the new queue (since it is passed by ref, dequeue will just consume it)
>> create a list of Tokens


Todos:
>> STRING: a machine that reads from " or ' to the matching quote. The only escapes are \n \t \\ \" \'
   CATCHALL if the line ends before the string is closed, or for any other escape
>> KEYWORD: after ReadNAME, a word that is in Keywords becomes a KEYWORD token instead of a NAME
>> INDENT and DEDENT
>> give each token its line and column, and print LINE:COL KIND TEXT (NEWLINE, INDENT, DEDENT, EOF print no text)
>> comments make no tokens: skip them instead of adding COMMENT
>> ';' is a CATCHALL, not a skip
>> CATCHALL for a tab, a character outside ASCII, or a backslash outside a string
>> INT: CATCHALL for a 0 in front (007, 00) and for a number that runs into a word (1and)
>> NAME: may start with '_'; CATCHALL for a name that starts with '__'
>> CATCHALL for operators that Python has and Mini-Python does not: +=, -=, <<, >> and the like
---------------------------------------------------------
*/

namespace Tokenizer;

public enum TokenTypes
{
    // Literals and identifiers
    NAME,
    KEYWORD,      // a word in Keywords, such as if or while (not produced yet: see Todos)
    INT,
    COMMENT,
    // Operators and punctuation
    EQUAL,        // =
    EQEQUAL,      // ==
    PLUS,         // +
    MINUS,        // -
    STAR,         // *
    DOUBLESTAR,   // **
    DOUBLESLASH,  // //
    PERCENT,      // %
    NOTEQUAL,     // !=
    LESS,         // <
    LESSEQUAL,    // <=
    GREATER,      // >
    GREATEREQUAL, // >=
    LPAR,         // (
    RPAR,         // )
    COMMA,        // ,
    COLON,        // :
    // Structure
    NEWLINE,
    INDENT,
    DEDENT,
    EOF,
    // Errors
    CATCHALL  // text that is not Mini-Python: its Text says what is wrong
}

public record Token(string Text, TokenTypes Type);
public class Tokenizer
{
    public Queue<char> input = new();
    public string system; // "unix": lines end with '\n'. "windows": lines end with '\r\n'

    // Python's 35 keywords. Not used yet (see Todos): a NAME in this list should become a KEYWORD.
    public static readonly List<string> Keywords =
    [
        "False", "None", "True", "and", "as", "assert", "async", "await",
        "break", "class", "continue", "def", "del", "elif", "else", "except",
        "finally", "for", "from", "global", "if", "import", "in", "is",
        "lambda", "nonlocal", "not", "or", "pass", "raise", "return", "try",
        "while", "with", "yield"
    ];

    public Tokenizer(string text, string system)
    {
        if(system != "unix" && system != "windows")
        {
            throw new ArgumentException($"system must be \"unix\" or \"windows\", not \"{system}\"");
        }
        this.system = system;

        foreach(char c in text)
        {
            input.Enqueue(c);
        }
    }

    public List<Token> Tokenize()
    {
        Stack<int> indents = new(); // indents stack

        List<Token> tokens = new();
        bool atLineStart = true;   // true at the very start and right after a '\n'
        bool lineHasCode = false;  // false for blank lines and comment-only lines

        indents.Push(0);

        while(input.Count > 0)
        {
            // ----------------------------- line start -----------------------------

            if(atLineStart)
            {
                atLineStart = false;
                int whitespace_len = Machines.ReadWHITESPACE(input).Length; // find whitespace length & consume

                if(whitespace_len > indents.Peek())
                {
                    indents.Push(whitespace_len);
                    tokens.Add(new Token("", TokenTypes.INDENT));
                }
                while(whitespace_len < indents.Peek())
                {
                    indents.Pop();
                    tokens.Add(new Token("", TokenTypes.DEDENT));
                }
                

                // blank lines and comment-only lines don't end a statement, so they get no NEWLINE
                lineHasCode = input.Count > 0 && !Regex.IsMatch(input.Peek().ToString(), @"[#\r\n]");
                if(input.Count == 0)
                {
                    break;
                }
            }

            char c = input.Dequeue();


            // ----------------------------- literals and identifiers ------------------------------

            if(Regex.IsMatch(c.ToString(), @"[a-zA-Z]")) // name
            {
                string result = Machines.ReadNAME(input);
                string newString = c.ToString() + result;

                // check if name is in keywords
                if(Keywords.Contains(newString))
                {
                    tokens.Add(new Token(newString, TokenTypes.KEYWORD));
                    continue;
                }
                tokens.Add(new Token(newString, TokenTypes.NAME));
                continue;


            }
            if(Regex.IsMatch(c.ToString(), @"[0-9]")) // int
            {
                string result = Machines.ReadINT(input);
                string newString = c.ToString() + result;
                tokens.Add(new Token(newString, TokenTypes.INT));
                continue;
            }

            // ----------------------------- operators ------------------------------

            // operators that may be two characters: the machine peeks at the next one

            if(Regex.IsMatch(c.ToString(), @"[=]")) // either equals or equal comparator
            {
                string result = Machines.ReadEQUAL(input);
                
                if(result.Length == 1)
                {
                    tokens.Add(new Token((c.ToString() + result), TokenTypes.EQEQUAL));
                    continue;
                }
                else if(result.Length == 0)
                {
                    tokens.Add(new Token(c.ToString(), TokenTypes.EQUAL));
                    continue;
                }
                throw new Exception("lmao how did u do ts");
            }

            if(Regex.IsMatch(c.ToString(), @"[*]")) // either multiply or power
            {
                string result = Machines.ReadSTAR(input);
 
                if(result.Length == 1)
                {
                    tokens.Add(new Token((c.ToString() + result), TokenTypes.DOUBLESTAR));
                    continue;
                }
                else if(result.Length == 0)
                {
                    tokens.Add(new Token(c.ToString(), TokenTypes.STAR));
                    continue;
                }
                throw new Exception("ReadSTAR read more than one extra character");
            }

            if(Regex.IsMatch(c.ToString(), @"[<]")) // either less or less-or-equal
            {
                string result = Machines.ReadLESS(input);

                if(result.Length == 1)
                {
                    tokens.Add(new Token((c.ToString() + result), TokenTypes.LESSEQUAL));
                    continue;
                }
                else if(result.Length == 0)
                {
                    tokens.Add(new Token(c.ToString(), TokenTypes.LESS));
                    continue;
                }
                throw new Exception("ReadLESS read more than one extra character");
            }

            if(Regex.IsMatch(c.ToString(), @"[>]")) // either greater or greater-or-equal
            {
                string result = Machines.ReadGREATER(input);

                if(result.Length == 1)
                {
                    tokens.Add(new Token((c.ToString() + result), TokenTypes.GREATEREQUAL));
                    continue;
                }
                else if(result.Length == 0)
                {
                    tokens.Add(new Token(c.ToString(), TokenTypes.GREATER));
                    continue;
                }
                throw new Exception("ReadGREATER read more than one extra character");
            }

            if(Regex.IsMatch(c.ToString(), @"[!]")) // not equal: '!' on its own is not an operator
            {
                Token token = Machines.ReadNOTEQUAL(input);
                tokens.Add(token);
                if(token.Type == TokenTypes.CATCHALL)
                {
                    return tokens; // stop: the program is not Mini-Python
                }
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[/]")) // floor division: '/' on its own is not Mini-Python
            {
                Token token = Machines.ReadDOUBLESLASH(input);
                tokens.Add(token);
                if(token.Type == TokenTypes.CATCHALL)
                {
                    return tokens; // stop: the program is not Mini-Python
                }
                continue;
            }

            // operators of one character

            if(Regex.IsMatch(c.ToString(), @"[+]")) // plus (no += yet)
            {
                Machines.ReadPLUS(input); // reads nothing for now: '+' is a single character
                tokens.Add(new Token(c.ToString(), TokenTypes.PLUS));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[-]")) // minus
            {
                tokens.Add(new Token(c.ToString(), TokenTypes.MINUS));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[%]")) // remainder
            {
                tokens.Add(new Token(c.ToString(), TokenTypes.PERCENT));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[(]")) // left parenthesis
            {
                tokens.Add(new Token(c.ToString(), TokenTypes.LPAR));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[)]")) // right parenthesis
            {
                tokens.Add(new Token(c.ToString(), TokenTypes.RPAR));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[,]")) // comma
            {
                tokens.Add(new Token(c.ToString(), TokenTypes.COMMA));
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @"[:]")) // colon
            {
                Machines.ReadCOLON(input); // reads nothing: ':' is a single character
                tokens.Add(new Token(c.ToString(), TokenTypes.COLON));
                continue;
            }

            // ----------------------------- format ------------------------------

            if(Regex.IsMatch(c.ToString(), @"#")) // comment, up to the end of the line
            {
                string result = Machines.ReadCOMMENT(input);
                tokens.Add(new Token(c.ToString() + result, TokenTypes.COMMENT));
                continue;
            }

            // end of a line: '\n' on unix, '\r\n' on windows (ReadNEWLINE reads the '\n' after the '\r')
            if((Regex.IsMatch(c.ToString(), @"\n") && system == "unix") || (Regex.IsMatch(c.ToString(), @"\r") && system == "windows"))
            {
                Token token = Machines.ReadNEWLINE(input, system);
                if(token.Type == TokenTypes.CATCHALL)
                {
                    tokens.Add(token);
                    return tokens; // stop: the program is not Mini-Python
                }
                if(lineHasCode)
                {
                    tokens.Add(token);
                }
                atLineStart = true;
                continue;
            }

            if(Regex.IsMatch(c.ToString(), @";"))
            {
                continue;
            }
            if(Regex.IsMatch(c.ToString(), @"[ \t]")) // whitespace
            {
                Machines.ReadWHITESPACE(input); // consume the rest of it, but don't make a token
                continue;
            }

            // ----------------------------- unknown ------------------------------

            // no rule matches this character, so the program is not Mini-Python
            tokens.Add(Machines.CatchAll(c));
            return tokens;
        }

        // ----------------------------- end of file ----------------------------

        // the last line may not end with '\n', but its statement still needs a NEWLINE
        if(lineHasCode && !atLineStart)
        {
            tokens.Add(new Token("", TokenTypes.NEWLINE));
        }
        tokens.Add(new Token(Machines.ReadEOF(input), TokenTypes.EOF));
        return tokens;

    }

}

class Program
{
    static void Main(string[] args)
    {
        string text = File.ReadAllText("/Users/patrick/Documents/GMR/Interpreter/Tokenizer/test.py");
        Tokenizer tokenizer = new(text, "unix");

        var tokens = tokenizer.Tokenize();

        foreach(Token token in tokens)
        {
            if(token.Type != TokenTypes.NEWLINE)
            {
                Console.WriteLine($"{token.Type} {token.Text}");
            }
            else
            {
                Console.WriteLine("NEWLINE");             
            }
        }
    }
}
