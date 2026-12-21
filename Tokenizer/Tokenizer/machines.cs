using System.Text;
using System.Text.RegularExpressions;

namespace Tokenizer;


// Each machine is called AFTER Program.cs has dequeued the first character.
// It reads the rest of the token and returns only that rest.
// A machine that can fail returns a whole Token instead: the token it read, or a CATCHALL
// token whose Text says what is wrong. Program.cs stops tokenizing when it gets a CATCHALL.
public class Machines
{
    // Literals and identifiers

    public static string ReadNAME(Queue<char> input)
    {
        StringBuilder sb = new();

        while(input.Count > 0 && Regex.IsMatch(input.Peek().ToString(), @"[a-zA-Z_0-9]"))
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadINT(Queue<char> input)
    {
        StringBuilder sb = new();

        while(input.Count > 0 &&  Regex.IsMatch(input.Peek().ToString(), @"[0-9]"))
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadCOMMENT(Queue<char> input)
    {
        StringBuilder sb = new();

        // stop BEFORE the '\n' so it still becomes a NEWLINE token ('\r' too, for Windows files)
        while(input.Count > 0 && input.Peek() != '\n' && input.Peek() != '\r')
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    // Whitespace

    public static string ReadWHITESPACE(Queue<char> input)
    {
        StringBuilder sb = new();

        // spaces and tabs only: '\n' is left alone so it still becomes a NEWLINE token
        while(input.Count > 0 && Regex.IsMatch(input.Peek().ToString(), @"[ \t]"))
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    // Operators and punctuation
    // The first character is already dequeued.

    public static string ReadEQUAL(Queue<char> input)
    {
        StringBuilder sb = new();

        // a second '=' makes it '==' (EQEQUAL); otherwise it's just '=' (EQUAL)
        if(input.Count > 0 && input.Peek() == '=')
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadPLUS(Queue<char> input)
    {
        // '+' is one character, already dequeued. Nothing more to read until '+=' is added.
        return "";
    }

    public static string ReadSTAR(Queue<char> input)
    {
        StringBuilder sb = new();

        // a second '*' makes it '**' (DOUBLESTAR); otherwise it's just '*' (STAR)
        if(input.Count > 0 && input.Peek() == '*')
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadLESS(Queue<char> input)
    {
        StringBuilder sb = new();

        // a '=' after it makes it '<=' (LESSEQUAL); otherwise it's just '<' (LESS)
        if(input.Count > 0 && input.Peek() == '=')
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadGREATER(Queue<char> input)
    {
        StringBuilder sb = new();

        // a '=' after it makes it '>=' (GREATEREQUAL); otherwise it's just '>' (GREATER)
        if(input.Count > 0 && input.Peek() == '=')
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    // Can fail: '!' is an operator only as part of '!='.
    public static Token ReadNOTEQUAL(Queue<char> input)
    {
        if(input.Count > 0 && input.Peek() == '=')
        {
            input.Dequeue();
            return new Token("!=", TokenTypes.NOTEQUAL);
        }
        return new Token("'!' is not an operator in Mini-Python (use '!=' or 'not')", TokenTypes.CATCHALL);
    }

    // Can fail: '/' is an operator only as part of '//'. Mini-Python has no '/' division.
    public static Token ReadDOUBLESLASH(Queue<char> input)
    {
        if(input.Count > 0 && input.Peek() == '/')
        {
            input.Dequeue();
            return new Token("//", TokenTypes.DOUBLESLASH);
        }
        return new Token("'/' is not an operator in Mini-Python (use '//')", TokenTypes.CATCHALL);
    }

    public static string ReadCOLON(Queue<char> input)
    {
        return "";
    }

    // Structure

    // Can fail. Called after the first character of the line end: '\n' on unix, '\r' on windows.
    public static Token ReadNEWLINE(Queue<char> input, string system)
    {
        // unix: the line end is just '\n', already dequeued
        if(system == "unix")
        {
            return new Token("\n", TokenTypes.NEWLINE);
        }
        // windows: the line end is '\r\n', and the '\r' is already dequeued
        if(input.Count > 0 && input.Peek() == '\n')
        {
            input.Dequeue();
            return new Token("\r\n", TokenTypes.NEWLINE);
        }
        return new Token("'\\r' without a '\\n' after it", TokenTypes.CATCHALL);
    }

    public static string ReadINDENT(Queue<char> input)
    {
        StringBuilder sb = new();

        // the rest of the spaces/tabs at the start of a line
        while(input.Count > 0 && (input.Peek() == ' ' || input.Peek() == '\t'))
        {
            char c = input.Dequeue();
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string ReadDEDENT(Queue<char> input)
    {
        // DEDENT has no text of its own (Python shows it as '').
        // It comes from comparing a line's indentation (read with ReadINDENT) to the previous level.
        return "";
    }

    public static string ReadEOF(Queue<char> input)
    {
        // emitted once the queue is empty: nothing to read
        return "";
    }

    // Catch-all

    // Called last, when no other rule matches the character c (already dequeued). Reads nothing more.
    public static Token CatchAll(char c)
    {
        return new Token($"Cannot parse code on character '{c}'", TokenTypes.CATCHALL);
    }
}
