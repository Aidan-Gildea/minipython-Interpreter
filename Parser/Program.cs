using Tokenizer;
using System;
using System.IO;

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

public enum Type
{
    
}



public class Parser
{
    public Node 
    public Parser()
    {
        
    }
}

class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("Hello, World!");
    }
}
