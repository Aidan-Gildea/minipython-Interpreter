using Tokenizer;
using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Net.Http.Headers;

namespace Parser;


/*
Notes:
sum ::= ... |
        ... |
        ...
is called a **rule**

the three ... are called productions

sum, term, etc that are functions are called nonterminals
+, INT are terminals



Strat: 
>> Take in a collection of tokens, which I will be converting into an AST
>> Ref my notes.md
>> create a node class that acts as the node that you will be using to have everything
>> work your way down from the grammar - start with program -> etc
>> recursive descent!!!
>> construct AST as you go down. Parser class, start with root Program node, 
>> 
*/


class Program
{

    static void PrintTokens(List<Token> tokens)
    {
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
    static void Main(string[] args)
    {
        // lexer
        string text = File.ReadAllText("../parser_test.py");
        MinipythonTokenizer tokenizer = new(text, "unix");
        List<Token> tokens = tokenizer.Tokenize();

        // PrintTokens(tokens);


        // parser
        MinipythonParser parser = new(tokens);

        if (!parser.VerifyEOF()) throw new Exception("Tokenizer failed bud"); 

        Node CST = parser.Parse();
        
        if(CST is FailNode) throw new Exception ("Parser failed bud");
        
        Node AST = parser.ASTify();

        // verify parser output
        Console.WriteLine(parser.ToSExpression());
        
    }
}


/*

NAME a
EQUAL =
INT 0
NEWLINE
KEYWORD while
NAME a
LESS <
INT 5
COLON :
NEWLINE
INDENT 
NAME print
LPAR (
NAME a
RPAR )
NEWLINE
NAME a
EQUAL =
NAME a
PLUS +
INT 1
NEWLINE
DEDENT 
EOF
*/
